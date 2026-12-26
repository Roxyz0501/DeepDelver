using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace DeepDelver;

internal sealed class Config
{
    [JsonRequired] public int Version { get; set; } = 1;
    public string Language { get; set; } = "";
    public bool AutoHud { get; set; } = true;
    public bool Radar { get; set; } = true;
    public bool Alerts { get; set; } = true;
    public bool ShowTips { get; set; } = true;
    public bool ShowChests { get; set; } = true;
    public bool ShowEnemies { get; set; } = true;
    public bool ThreatMarkers { get; set; } = true;
    public bool ThreatOverlay { get; set; } = true;
    public int ThreatLimit { get; set; } = 4;
    public int ThreatX { get; set; } = 98;
    public int ThreatY { get; set; } = 15;
    public bool ShowCasts { get; set; } = true;
    public bool ShowTrail { get; set; } = true;
    public bool ShowMap { get; set; } = true;
    public bool LockHud { get; set; }
    public int Reserve { get; set; } = 8;
    public int Range { get; set; } = 45;
    public int DangerHp { get; set; } = 35;
    public int WarnMinutes { get; set; } = 10;
    public float Scale { get; set; } = 1;
    public Dictionary<string, string> Notes { get; set; } = [];

    internal bool Valid() => Version == 1 && Reserve is >= 0 and <= 60 && Range is >= 1 and <= 250
        && DangerHp is >= 0 and <= 100 && WarnMinutes is >= 0 and <= 60 && Scale is >= 0.25f and <= 4
        && ThreatLimit is >= 1 and <= 6 && ThreatX is >= 0 and <= 100 && ThreatY is >= 0 and <= 100
        && Notes is { Count: <= 128 } && Notes.All(n => n.Key.Length <= 64 && n.Value is { Length: <= 4096 });
}

internal sealed partial class Storage : IDisposable
{
    private sealed class Attempts
    {
        public int Failures { get; private set; }
        public string? Error { get; private set; }
        private long next;
        public bool Stopped => Failures >= 3;
        public bool Ready(long now, bool flush = false) => !Stopped && (flush || now >= next);
        public void Reset() { Failures = 0; next = 0; Error = null; }
        public void Fail(string operation, Exception e, long now)
        {
            Failures++;
            Error = $"{operation}: {e.GetType().Name} (0x{e.HResult:X8})";
            next = now + 10_000;
        }
    }

    private const int MaxConfigBytes = 4 * 1024 * 1024;
    private readonly object gate = new();
    private readonly string directory;
    private readonly string file;
    private readonly string initialLanguage;
    private readonly Func<long> clock;
    private readonly Attempts settings = new();
    private long revision;
    private long savedRevision;
    private long nextSave;
    private bool disposed;
    private bool loading = true;
    private bool prunePending;
    private byte[]? original;
    private byte[]? saved;

    public Config Config { get; private set; }
    public bool Recovered { get; private set; }
    public bool Failed => settings.Stopped || history.Stopped || reads.Stopped || overflow;
    public string? Error => overflow ? "Run queue full" : settings.Error ?? history.Error ?? reads.Error;

    public Storage(string directory, string? gameLanguage, string? uiLanguage,
        string? launcherLanguage = null, Func<long>? clock = null)
    {
        this.directory = directory;
        file = Path.Combine(directory, "settings.json");
        runs = Path.Combine(directory, "runs");
        this.clock = clock ?? (() => Environment.TickCount64);
        initialLanguage = Resolve(null, gameLanguage, uiLanguage, launcherLanguage);
        Config = new Config { Language = initialLanguage };
        var now = this.clock();
        nextSave = now + 60_000;
        Save(now, false);
    }

    public static string Resolve(string? saved, string? game, string? ui, string? launcher = null)
        => Code(saved) ?? Code(game) ?? Code(ui) ?? Code(launcher) ?? "en";

    public static int LanguageIndex(string code) => code switch
    {
        "ja" => 0, "de" => 2, "fr" => 3, "ko" => 4, "zh-Hans" => 5, "zh-Hant" => 6, _ => 1
    };

    private static string? Code(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var parts = value.Trim().ToLowerInvariant().Replace('_', '-').Split('-');
        return parts[0] switch
        {
            "ja" or "japanese" or "日本語" => "ja",
            "en" or "english" => "en",
            "de" or "german" => "de",
            "fr" or "french" => "fr",
            "ko" or "korean" => "ko",
            "simplifiedchinese" => "zh-Hans",
            "traditionalchinese" => "zh-Hant",
            "zh" when parts.Contains("hans") => "zh-Hans",
            "zh" when parts.Contains("hant") => "zh-Hant",
            "zh" when parts.Length > 1 && parts[1] is "cn" or "sg" => "zh-Hans",
            "zh" when parts.Length > 1 && parts[1] is "tw" or "hk" or "mo" => "zh-Hant",
            _ => null
        };
    }

    // UI mutations are immediate on the framework thread. Save only the revision sampled before I/O.
    public void Changed() { lock (gate) if (!disposed) revision++; }

    public void Tick() => Pump(false);
    public void Flush() => Pump(true);

    private void Pump(bool flush)
    {
        lock (gate)
        {
            if (disposed) return;
            var now = clock();
            if (flush || now >= nextSave || settings.Failures > 0) Save(now, flush);
            if (pending.Count > 0) Drain(now, flush);
        }
    }

    public void Retry()
    {
        lock (gate)
        {
            if (disposed) return;
            if (reads.Failures > 0)
            {
                index = null;
                pages.Clear();
            }
            history.Reset();
            reads.Reset();
            settings.Reset();
            overflow = false;
            Flush();
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            Flush();
            disposed = true;
            pages.Clear();
            index = null;
        }
    }

    private void Save(long now, bool flush)
    {
        if (!settings.Ready(now, flush)) return;
        try
        {
            if (loading) Load();
            if (flush || now >= nextSave || settings.Failures > 0 || Recovered && saved == null)
            {
                nextSave = now + 60_000;
                if (savedRevision != revision)
                {
                    var snapshot = revision;
                    if (!Config.Valid() || Code(Config.Language) != Config.Language || string.IsNullOrEmpty(Config.Language))
                        throw new InvalidDataException();
                    var bytes = JsonSerializer.SerializeToUtf8Bytes(Config);
                    if (!bytes.AsSpan().SequenceEqual(saved)) Commit(bytes);
                    saved = bytes;
                    savedRevision = snapshot;
                }
                if (prunePending) Prune();
            }
            settings.Reset();
        }
        catch (Exception e) when (Recoverable(e))
        {
            settings.Fail("Settings", e, now);
        }
    }

    private static bool Recoverable(Exception e) => e is IOException or UnauthorizedAccessException
        or JsonException or InvalidDataException or InvalidOperationException or ArgumentException;

    private static Config? Decode(byte[]? bytes)
    {
        if (bytes == null) return null;
        try
        {
            var value = JsonSerializer.Deserialize<Config>(bytes);
            return value?.Valid() == true ? value : null;
        }
        catch (JsonException) { return null; }
    }

    private void Load()
    {
        original = Read(file, MaxConfigBytes);
        var loaded = Decode(original);
        if (loaded != null) saved = JsonSerializer.SerializeToUtf8Bytes(loaded);
        else
        {
            Recovered = original != null;
            foreach (var backup in Backups())
            {
                Recovered = true;
                loaded = Decode(Read(backup, MaxConfigBytes));
                if (loaded != null) break;
            }
        }
        var value = loaded ?? new Config();
        value.Language = Code(value.Language) ?? initialLanguage;

        // A transient lock at startup must not discard any edits made before the first successful read.
        if (revision != 0)
        {
            var defaults = JsonSerializer.SerializeToNode(new Config { Language = initialLanguage })!.AsObject();
            var merged = JsonSerializer.SerializeToNode(value)!.AsObject();
            foreach (var (key, change) in JsonSerializer.SerializeToNode(Config)!.AsObject())
                if (key != nameof(Config.Notes) && !JsonNode.DeepEquals(change, defaults[key]))
                    merged[key] = change?.DeepClone();
            value = merged.Deserialize<Config>()!;
            foreach (var (key, note) in Config.Notes) value.Notes[key] = note;
        }
        Config = value;
        if (saved == null || !JsonSerializer.SerializeToUtf8Bytes(value).AsSpan().SequenceEqual(saved)) revision++;
        loading = false;
    }

    private IEnumerable<string> Backups()
    {
        if (!Directory.Exists(directory)) return [];
        return Directory.EnumerateFiles(directory, "settings.??????????.bak")
            .Where(p => Path.GetFileName(p).Length == 23 &&
                long.TryParse(Path.GetFileName(p).AsSpan(9, 10), NumberStyles.None, CultureInfo.InvariantCulture, out _))
            .OrderDescending(StringComparer.Ordinal);
    }

    private void Commit(byte[] bytes)
    {
        Directory.CreateDirectory(directory);
        var prior = Read(file, MaxConfigBytes);
        var backups = Backups().ToArray();
        if (!bytes.AsSpan().SequenceEqual(prior))
        {
            if ((prior == null) != (original == null) || !prior.AsSpan().SequenceEqual(original))
                throw new IOException("Settings changed outside Deep Delver");
            string? archive = null;
            if (prior != null)
            {
                var generation = backups.Length == 0 ? 1 :
                    long.Parse(Path.GetFileName(backups[0]).AsSpan(9, 10), CultureInfo.InvariantCulture) + 1;
                archive = Path.Combine(directory, Decode(prior) == null
                    ? $"damaged-{Guid.NewGuid():N}.json"
                    : FormattableString.Invariant($"settings.{generation:D10}.bak"));
            }
            Write(file, bytes, archive);
        }
        original = bytes;
        prunePending = backups.Length >= 3;
    }

    // Pruning failure must not roll back the saved revision or trigger another rotation.
    private void Prune()
    {
        int valid = 0;
        foreach (var backup in Backups())
            if (Decode(Read(backup, MaxConfigBytes)) != null && ++valid > 3) File.Delete(backup);
        prunePending = false;
    }

    private static byte[]? Read(string path, int limit)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (stream.Length > limit) return [];
            var bytes = new byte[(int)stream.Length];
            stream.ReadExactly(bytes);
            return bytes;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return null; }
    }

    private static void Write(string path, byte[] bytes, string? archive = null)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(true);
            }
            if (!bytes.AsSpan().SequenceEqual(Read(temp, bytes.Length))) throw new IOException("Verification failed");
            if (archive == null) File.Move(temp, path);
            else File.Replace(temp, path, archive);
        }
        finally { File.Delete(temp); }
    }
}
