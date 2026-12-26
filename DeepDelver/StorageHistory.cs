using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace DeepDelver;

internal sealed record Run(Guid Id, DateTimeOffset Started, int Dungeon, int First, int Last,
    int Seconds, int Deaths, bool Cleared, int[] Splits);

internal sealed partial class Storage
{
    public const int PageSize = 10;
    private const int PageLimit = 3;
    private const int PendingLimit = 32;
    private readonly string runs;
    private readonly Attempts history = new();
    private readonly Attempts reads = new();
    private readonly Queue<Run> pending = new();
    private readonly List<(int Number, IReadOnlyList<Run> Runs)> pages = new(PageLimit);
    private static readonly JsonSerializerOptions HistoryJson = new() { RespectRequiredConstructorParameters = true };
    private static readonly IComparer<string> Newest = Comparer<string>.Create((x, y) => string.CompareOrdinal(y, x));
    private List<string>? index;
    private bool overflow;

    // Use the event's UTC start, not the local day at delivery or retry.
    private string FileFor(Run run)
    {
        var stamp = run.Started.UtcDateTime;
        return Path.Combine(runs, stamp.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            FormattableString.Invariant($"{stamp:HHmmssfffffff}-{run.Id:N}.json"));
    }

    private static bool Valid(Run run) => run.Id != Guid.Empty && run.Dungeon is >= 1 and <= 4
        && run.First >= 1 && run.Last >= run.First && run.Last <= 200
        && run.Seconds >= 0 && run.Deaths >= 0 && run.Splits is { Length: <= 200 }
        && run.Splits.All(x => x >= 0);

    private Run? DecodeRun(string path, byte[]? bytes)
    {
        if (bytes != null)
        {
            try
            {
                var run = JsonSerializer.Deserialize<Run>(bytes, HistoryJson);
                if (run != null && Valid(run) && FileFor(run) == path) return run;
            }
            catch (JsonException) { }
        }
        Recovered = true;
        return null;
    }

    // Runs commit at their completion boundary. Only transient write failures need a backlog.
    public void Record(Run run)
    {
        lock (gate)
        {
            if (disposed || pending.Any(p => p.Id == run.Id && p.Started == run.Started)) return;
            if (pending.Count == PendingLimit)
            {
                overflow = true;
                return;
            }
            if (!Valid(run))
            {
                history.Fail("Invalid run", new InvalidDataException(), clock());
                return;
            }
            pending.Enqueue(run with { Splits = (int[])run.Splits.Clone() });
            Drain(clock(), false);
        }
    }

    private void Drain(long now, bool flush)
    {
        if (!history.Ready(now, flush)) return;
        while (pending.TryPeek(out var run))
        {
            try
            {
                var path = FileFor(run);
                var existing = Read(path, 8192);
                if (existing == null)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    Write(path, JsonSerializer.SerializeToUtf8Bytes(run));
                }
                else if (DecodeRun(path, existing) == null)
                {
                    // Replays preserve the original valid transaction, even across a time zone change.
                    // An unreadable transaction is retained alongside its verified replacement.
                    Write(path, JsonSerializer.SerializeToUtf8Bytes(run), path + $".damaged-{Guid.NewGuid():N}");
                    pages.Clear();
                }
                if (index != null)
                {
                    int position = index.BinarySearch(path, Newest);
                    if (position < 0)
                    {
                        index.Insert(~position, path);
                        pages.Clear();
                    }
                }
                pending.Dequeue();
                history.Reset();
            }
            catch (Exception e) when (Recoverable(e))
            {
                history.Fail("Save run", e, now);
                return;
            }
        }
    }

    // Filenames are the index. Read no run bodies until their page is requested.
    private void BuildIndex()
    {
        var paths = new List<string>();
        if (Directory.Exists(runs))
        {
            var options = new EnumerationOptions { IgnoreInaccessible = false, AttributesToSkip = FileAttributes.ReparsePoint };
            foreach (string day in Directory.EnumerateDirectories(runs, "*", options))
            {
                if (!DateOnly.TryParseExact(Path.GetFileName(day), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out _)) continue;
                foreach (string path in Directory.EnumerateFiles(day, "*.json", options))
                {
                    var name = Path.GetFileNameWithoutExtension(path);
                    if (name.Length == 46 && name[13] == '-' && Guid.TryParseExact(name.AsSpan(14), "N", out _)
                        && TimeOnly.TryParseExact(name.AsSpan(0, 13), "HHmmssfffffff", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                        paths.Add(path);
                }
            }
        }
        paths.Sort(Newest);
        index = paths;
    }

    public int Count
    {
        get
        {
            lock (gate)
            {
                if (disposed) return 0;
                if (index == null && reads.Ready(clock()))
                {
                    try { BuildIndex(); reads.Reset(); }
                    catch (Exception e) when (Recoverable(e)) { reads.Fail("Index runs", e, clock()); }
                }
                return index?.Count ?? 0;
            }
        }
    }

    public IReadOnlyList<Run> Page(int page)
    {
        lock (gate)
        {
            if (disposed || page < 0 || (long)page * PageSize >= Count) return [];
            foreach (var cached in pages)
                if (cached.Number == page) return cached.Runs;
            if (!reads.Ready(clock())) return [];
            try
            {
                var result = new List<Run>(PageSize);
                for (int i = page * PageSize; i < index!.Count && i / PageSize == page; i++)
                {
                    var run = DecodeRun(index[i], Read(index[i], 8192));
                    if (run != null) result.Add(run);
                }
                reads.Reset();
                if (pages.Count == PageLimit) pages.RemoveAt(0);
                pages.Add((page, result));
                return result;
            }
            catch (Exception e) when (Recoverable(e))
            {
                reads.Fail("Read runs", e, clock());
                return [];
            }
        }
    }
}
