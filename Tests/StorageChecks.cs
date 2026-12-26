using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace DeepDelver;

internal static class StorageChecks
{
    public static int Run()
    {
        string root = Path.Combine(AppContext.BaseDirectory, $"storage-{Guid.NewGuid():N}");
        var checks = 0;
        void Check(bool value, string name)
        {
            if (!value) throw new InvalidOperationException($"Storage: {name}");
            checks++;
        }

        string[] languages = ["ja", "en", "de", "fr", "ko", "zh-Hans", "zh-Hant"];
        foreach (var (key, expected) in new Dictionary<string, string>
        {
            ["ja_JP"] = "ja", ["EN-us"] = "en", ["en-GB"] = "en", ["de-DE"] = "de",
            ["fr-FR"] = "fr", ["ko_kr"] = "ko", ["Japanese"] = "ja", ["English"] = "en",
            ["French"] = "fr", ["German"] = "de", ["Korean"] = "ko", ["zh-CN"] = "zh-Hans",
            ["zh-SG"] = "zh-Hans", ["zh_TW"] = "zh-Hant", ["zh-HK"] = "zh-Hant",
            ["zh-MO"] = "zh-Hant", ["zh-Hans-TW"] = "zh-Hans", ["zh-HANT-CN"] = "zh-Hant"
        })
        {
            Check(Storage.Resolve("Auto", key, "it", "zh") == expected, "game language " + key);
            Check(Storage.Resolve(null, "zh", key, "ja") == expected, "UI language " + key);
            Check(Storage.Resolve("unknown", null, "zh", key) == expected, "launcher language " + key);
        }
        Check(Storage.Resolve(null, null, null) == "en", "no language sources");
        Check(Storage.Resolve("Auto", "zh", "zz", null) == "en", "ambiguous or unsupported");
        Check(Storage.Resolve(null, "Japanese", "en") == "ja", "game priority");
        Check(Storage.Resolve("日本語", "English", "en") == "ja", "saved priority");

        Directory.CreateDirectory(root);
        try
        {
            var file = Path.Combine(root, "settings.json");
            long now = 0;
            Storage Open() => new(root, "Japanese", "en", clock: () => now);
            string[] Backups() => Directory.GetFiles(root, "settings.*.bak").OrderDescending(StringComparer.Ordinal).ToArray();
            Config Read(string path) => JsonSerializer.Deserialize<Config>(File.ReadAllBytes(path))!;
            var first = Open();
            Check(first.Config.Language == "ja" && !first.Recovered && !first.Failed, "initial state");
            for (int i = 0; i < 1000; i++)
            {
                first.Config.Range = 10 + i % 100;
                first.Changed();
            }
            now = 59_999;
            first.Tick();
            Check(!File.Exists(file), "no early save");
            now++;
            first.Tick();
            Check(Read(file).Range == 109 && Backups().Length == 0, "one save at 60 s");
            long firstBytes = new FileInfo(file).Length;
            File.SetLastWriteTimeUtc(file, DateTime.UnixEpoch.AddHours(3));
            var marker = File.GetLastWriteTimeUtc(file);
            for (int i = 0; i < 5; i++) { now += 60_000; first.Tick(); }
            first.Config.Range = 88;
            first.Changed();
            first.Config.Range = 109;
            first.Changed();
            first.Flush();
            Check(File.GetLastWriteTimeUtc(file) == marker && Backups().Length == 0, "unchanged and reverted");
            first.Config.Notes["3-90"] = "한글 / 臺灣 / 罠";
            first.Changed();
            Parallel.For(0, 32, _ => first.Flush());
            Check(Backups().Length == 1 && Read(file).Notes["3-90"] == first.Config.Notes["3-90"], "single writer");
            Parallel.Invoke(first.Flush, () => { first.Config.Radar = false; first.Changed(); }, first.Flush);
            first.Flush();
            Check(!Read(file).Radar && Backups().Length == 2, "additional edit retained");
            first.Config.ShowMap = false;
            first.Changed();
            first.Dispose();
            Check(!Read(file).ShowMap && Backups().Length == 3, "exit flush");
            var snapshot = File.ReadAllBytes(file);
            first.Config.ShowMap = true;
            first.Changed();
            first.Tick();
            first.Flush();
            first.Retry();
            first.Dispose();
            Check(File.ReadAllBytes(file).SequenceEqual(snapshot), "no writes after disposal");

            for (int i = 0; i < languages.Length; i++)
            {
                using (var edit = Open())
                {
                    Check(Storage.LanguageIndex(languages[i]) == i, "language index");
                    edit.Config.Language = languages[i];
                    edit.Config.Range = 30 + i;
                    edit.Changed();
                }
                using var restart = new Storage(root, "German", "ko");
                Check(restart.Config.Language == languages[i] && restart.Config.Range == 30 + i, "saved language on restart");
                Check(!restart.Config.ShowMap && !restart.Recovered, "valid primary wins");
            }
            Check(Backups().Select(p => Read(p).Range).SequenceEqual(new[] { 35, 34, 33 }), "three generations");
            File.WriteAllText(Backups()[0], "{");
            File.WriteAllText(file, "{\"Version\":1,\"Range\":-1}");
            using (var restored = Open())
            {
                Check(restored.Recovered && restored.Config.Range == 34, "newest valid backup");
                Check(Read(file).Range == 34 && Directory.GetFiles(root, "damaged-*.json").Length == 1, "repair and quarantine");
            }
            using (var again = Open()) Check(!again.Recovered && again.Config.Range == 34, "repair survives restart");
            File.WriteAllText(file, "{\"Version\":1,\"Language\":\"Auto\",\"Range\":75}");
            using (var legacy = Open()) Check(legacy.Config.Language == "ja" && legacy.Config.Range == 75, "unknown locale preserves config");
            Check(Read(file).Language == "ja", "canonical locale persisted");
            using (var locked = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                using var blocked = Open();
                Check(blocked.Error != null && !blocked.Failed, "first load failure");
                blocked.Config.ShowTips = false;
                blocked.Changed();
                now += 10_000;
                blocked.Tick();
                for (int i = 0; i < 10_000; i++) blocked.Tick();
                Check(!blocked.Failed, "throttled load retry");
                now += 10_000;
                blocked.Tick();
                Check(blocked.Failed, "three failures stop load");
                locked.Dispose();
                now += 90_000;
                blocked.Tick();
                Check(blocked.Failed, "still suspended after unlock");
                blocked.Retry();
                Check(!blocked.Failed && blocked.Error == null && !Read(file).ShowTips && Read(file).Range == 75, "retry merges edits");
            }
            using (var retry = Open())
            {
                var before = Backups();
                retry.Config.Range = 100;
                retry.Changed();
                using (var locked = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    for (int i = 0; i < 3; i++) { now += 60_000; retry.Tick(); }
                    Check(retry.Failed && before.SequenceEqual(Backups()), "failed writes never rotate");
                }
                retry.Flush();
                Check(Read(file).Range == 75 && retry.Failed, "bounded write attempts");
                retry.Retry();
                Check(Read(file).Range == 100 && retry.Error == null, "explicit resume");
            }
            using (var prune = Open())
            {
                var oldest = Backups().Last();
                using (var locked = new FileStream(oldest, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    prune.Config.Range = 101;
                    prune.Changed();
                    prune.Flush();
                    Check(Read(file).Range == 101 && prune.Error != null, "commit precedes backup cleanup");
                }
                prune.Retry();
                Check(Backups().Count(p => File.ReadAllText(p) != "{") == 3 && Read(file).Range == 101 &&
                    Read(Backups().First()).Range == 100, "retry cleanup without replacing previous backup");
            }

            var folder = Path.Combine(root, "runs");
            var midnight = new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.FromHours(9));
            var records = Enumerable.Range(0, 37).Select(i =>
                new Run(Guid.NewGuid(), midnight.AddSeconds(i - 1), 1 + i % 4, 89, 90, 300, i, true, [0, 300])).ToArray();
            using (var log = Open())
            {
                Check(log.Count == 0 && log.Page(0).Count == 0, "empty history");
                File.WriteAllText(folder, "blocking file");
                log.Record(records[0]);
                for (int i = 0; i < 2; i++) { now += 10_000; log.Tick(); }
                Check(log.Failed, "run failures bounded");
                File.Delete(folder);
                now += 60_000;
                log.Tick();
                Check(!Directory.Exists(folder), "run writes suspended");
                log.Retry();
                Check(log.Count == 1 && log.Page(0).Single().Id == records[0].Id, "pending run committed");
                var initial = log.Page(0);
                foreach (var run in records.Reverse()) log.Record(run);
                Check(log.Count == records.Length && !ReferenceEquals(initial, log.Page(0)), "delayed insert invalidation");
                Check(Directory.GetFiles(Path.Combine(folder, "2026-12-29")).Length == 1 &&
                    Directory.GetFiles(Path.Combine(folder, "2026-12-30")).Length == 36, "partition at UTC midnight");
                Check(log.Page(0)[0].Id == records[^1].Id && log.Page(3)[^1].Id == records[0].Id, "newest first");
                Check(log.Page(-1).Count == 0 && log.Page(int.MaxValue).Count == 0, "invalid pages");
            }
            var files = Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories);
            long runBytes = files.Sum(p => new FileInfo(p).Length);
            Check(files.Length == records.Length, "one file per transaction");
            using (var reopened = Open())
            {
                var latest = files.OrderDescending(StringComparer.Ordinal).First();
                var written = File.GetLastWriteTimeUtc(latest);
                reopened.Record(records[^1]);
                Check(reopened.Count == records.Length && File.GetLastWriteTimeUtc(latest) == written, "restart deduplication");
                reopened.Record(records[^1] with { Started = records[^1].Started.ToUniversalTime(), Deaths = 99 });
                Check(reopened.Page(0)[0].Deaths == 36 && reopened.Error == null, "first immutable event wins after offset change");
                var all = Enumerable.Range(0, 4).SelectMany(reopened.Page).ToArray();
                Check(all.Select(r => r.Id).SequenceEqual(records.Reverse().Select(r => r.Id)), "all dates after restart");
                Check(all.All(r => r.Splits.SequenceEqual(new[] { 0, 300 })), "split round trip");
                var cached = reopened.Page(0);
                using (var locked = new FileStream(latest, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    bool reused = true;
                    long start = GC.GetAllocatedBytesForCurrentThread();
                    for (int i = 0; i < 100_000; i++) reused &= ReferenceEquals(cached, reopened.Page(0));
                    long allocated = GC.GetAllocatedBytesForCurrentThread() - start;
                    Check(reused && reopened.Error == null, "no repeated reads");
                    Console.WriteLine($"Storage: 1,000 edits -> 1 save ({firstBytes} B), five idle cycles -> 0, 37 runs -> {runBytes} B, 100,000 cached reads -> {allocated} allocated B.");
                }
                File.WriteAllText(latest, "invalid");
            }
            using (var damaged = Open())
            {
                Check(damaged.Page(0).Count == 9 && damaged.Recovered && damaged.Page(1).Count == 10, "isolate damaged history");
                damaged.Record(records[^1]);
                Check(damaged.Page(0).Count == 10 && Directory.GetFiles(folder, "*.damaged-*", SearchOption.AllDirectories).Length == 1,
                    "repair from a replay preserves damaged bytes");
                damaged.Dispose();
                damaged.Record(records[0] with { Id = Guid.NewGuid() });
                Check(Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories).Length == 37, "no history after shutdown");
            }
            Check(Directory.GetFiles(root, "*.tmp", SearchOption.AllDirectories).Length == 0, "no leftover staging files");
        }
        finally { Directory.Delete(root, true); }
        return checks;
    }
}
