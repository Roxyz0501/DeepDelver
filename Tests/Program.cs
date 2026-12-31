using System.Numerics;
using System.Reflection;
using DeepDelver;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ManagedFontAtlas;
using Lumina;
using Lumina.Data;
using Roxyz0501.Dalamud.CommonUi;
using static DeepDelver.Route;

internal static class Program
{
    private static int total;
    private static void Check(bool ok, string what)
    {
        if (!ok) throw new InvalidOperationException(what);
        total++;
    }

    private static void Main()
    {
        string game = Environment.GetEnvironmentVariable("FFXIV_SQPACK") ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            "SquareEnix", "FINAL FANTASY XIV - A Realm Reborn", "game", "sqpack");
        using var data = Directory.Exists(game)
            ? new GameData(game, new LuminaOptions { DefaultExcelLanguage = Language.Japanese }) : null;
        Console.WriteLine($"Game sheets: {data != null}");
        Add("Storage", StorageChecks.Run());
        Add("Live", LiveChecks.Run(data));
        Add("Services", HostChecks.Run());
        Add("Threat geometry and persistence", ThreatChecks.Logic());
        CommandChecks.Definitions(Check);
        Logic();
        if (data != null) Ui(data);
        Console.WriteLine($"Passed {total} checks.");
    }

    private static void Add(string name, int n) { total += n; Console.WriteLine($"{name}: {n}"); }

    private static void Logic()
    {
        foreach (var (key, row) in Loc.Messages)
        {
            Check(row.Length == 7, key);
            for (int i = 0; i < 7; i++) Check(!string.IsNullOrWhiteSpace(row[i]) && Loc.Get(i,key) == row[i], key);
        }
        for (int i = 0; i < 7; i++)
        {
            Check(Storage.LanguageIndex(StandardPluginTabs.Languages[i].Code) == i, "language index");
            for (int d = 1; d <= 4; ++d)
                for (int f = 10; f <= Last(d); f += 10)
                    Check(!string.IsNullOrWhiteSpace(Guide.Tip(d, f, i)), $"tip {d}/{f}/{i}");
        }
        int mapped = 0;
        for (uint id = 1; id <= 20000; ++id)
        {
            if (Guide.Enemy(id, 0) == "") continue;
            ++mapped;
            for (int i = 0; i < 7; ++i) Check(!string.IsNullOrWhiteSpace(Guide.Enemy(id,i)), "enemy advice");
        }
        Console.WriteLine($"Locale keys: {Loc.Messages.Count}. Enemy IDs: {mapped}.");
        Check(mapped >= 80 && Guide.Enemy(0,0) == "", "enemy coverage");
        Check(PerFloor(1,1,3600,9) == 340 && PerFloor(1,9,500,9) == 0, "pace");
        Check(PerFloor(1,191,3600,9) == 400 && PerFloor(2,91,3600,9) == 400, "no boss reserve");
        Check(PerFloor(3,91,3600,8) == 390 && PerFloor(4,98,500,8) == 20, "99 boss");
        Check(PerFloor(4,99,100,5) == -1 && PerFloor(4,100,100,0) == -1, "reward room");
        Check(PerFloor(2,1,-1,0) == -1 && Time(-1) == "--:--", "unknown");
        var t = new Expedition();
        var now = DateTimeOffset.UtcNow;
        Check(t.Observe(2,11,false,0,now), "entry");
        Check(!t.Observe(2,11,true,12000,now), "death");
        t.Observe(2,11,true,12800,now);
        t.Observe(2,12,false,14900,now);
        t.Observe(2,14,false,21000,now);
        t.Observe(2,14,true,26000,now);
        Check(t.NewSet(2,21) && t.NewSet(3,14) && !t.NewSet(2,15), "boundary");
        var r = t.Finish(true);
        Check(r is { Deaths: 2, First: 11, Last: 14, Seconds: 26, Splits: [14,7,0,5], Cleared:true }, "splits");
        Check(t.Finish(false) == null, "dedup");
        var survey = new Survey();
        for (int i = 0; i < 300; i++) { survey.Move(new(i*2,0), true); survey.Mark(); survey.Mark(); }
        Check(survey.Marks.Count == 24 && survey.Trail.Count == 160, "capacity");
        survey.Undo();
        Check(survey.Marks.Count == 23, "undo");
        survey.Move(default, true);
        Check(survey.Trail.Count == 1, "teleport");
        survey.Clear();
        Check(survey.Marks.Count + survey.Trail.Count == 0, "floor reset");
        foreach (var (id, kind) in new (uint, Kind)[] { (2007187,Kind.Return), (2009507,Kind.Exit),
            (2013287,Kind.Exit), (2014755,Kind.Return), (2007191,Kind.Chest), (2007543,Kind.Hoard) })
            Check(Survey.Point(id) == kind, "points");
        Check(Survey.Point(0) == null, "unmapped");
        survey.Contacts.Add(new(Kind.Enemy, default, 20, "A", 14037, 81));
        Check(!survey.BossPair(4,99,out _,out _), "missing sibling");
        survey.Contacts.Add(new(Kind.Enemy, default, 21, "B", 14038, 55));
        Check(survey.BossPair(4,99,out var grief,out var eater) && grief.Hp - eater.Hp == 26, "paired health");
        Check(!survey.BossPair(3,99,out _,out _) && !survey.BossPair(4,98,out _,out _), "pair gating");
        survey.HideContacts();
        Check(!survey.BossPair(4,99,out _,out _), "no stale health");
    }

    private static unsafe void Ui(GameData data)
    {
        var output = Directory.CreateDirectory(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../test-output"))).FullName;
        var testRoot = Path.Combine(output, Guid.NewGuid().ToString("N"));
        var ctx = ImGui.CreateContext();
        try
        {
            var io = ImGui.GetIO();
            CommandChecks.Bind();
            io.IniFilename = null;
            io.DeltaTime = 1f/60;
            io.ConfigInputTrickleEventQueue = false;
            io.DisplaySize = new(1380,724);
            var live = new Live(null, data.Excel);
            foreach (var id in Bags.Ids)
                Check(data.GetExcelSheet<Lumina.Excel.Sheets.Item>()!.GetRow(id).Name.ExtractText().Length > 0, "bag item");
            Check(live.Enemies().Length == 85 && live.Enemies().All(e => !e.Name.StartsWith('#')), "enemy names");
            Check(LiveChecks.Populate(live), "snapshot");
            string extra = "ミミック怨念マンティコアテスト幻惑の祭壇" + string.Concat(Enumerable.Range(1,4).Select(live.DungeonName))
                + string.Concat(Enumerable.Range(1,4).SelectMany(live.Catalog).Select(s => s.Name+s.Description))
                + string.Concat(live.Enemies().Select(e => e.Name)) + string.Concat(live.Effects.Select(s => s.Name+s.Description));
            using var fonts = new Fonts(DispatchProxy.Create<IFontAtlas,FontProxy>(), extra);
            io.Fonts.Build();
            foreach (var face in FontProxy.Faces)
                foreach (var c in Loc.FontText().Distinct().Where(c => !char.IsControl(c)))
                    Check(face.FindGlyphNoFallback(c) != null, $"missing glyph U+{(int)c:X4}");
            var textures = Renderer.ReadTextures();
            using var storage = new Storage(testRoot,"Japanese","en");
            for (int i = 0; i < 13; i++) storage.Record(new Run(Guid.NewGuid(), DateTimeOffset.UnixEpoch.AddDays(i),
                3, 91, 100, 2810, 0, true, [210,260,250,280,355,355,255,225,590,30]));
            int changes = 0;
            var panel = new DeepDelver.Panel(storage, live, () => changes++, _ => {}) { Open = true, Ready = true };
            panel.Trip.Observe(4, 79, false, 0, DateTimeOffset.UnixEpoch);
            panel.Trip.Observe(4, 79, false, 79000, DateTimeOffset.UnixEpoch);
            panel.NewFloor();
            var s = panel.Survey;
            s.Hp = 74;
            s.Chests = 2;
            s.Threats = 1;
            s.Facing = -2.6f;
            foreach (var p in new Vector2[] {new(-31,22),new(-21,23),new(-11,23),new(-5,14),new(-5,5),new(0,0)}) s.Move(p, true);
            s.Contacts.AddRange([
                new(Kind.Enemy,new(-7,-6),9,"ミミック",2566,64,true,true,"怨念",1.8f,true,true,.7f),
                new(Kind.Ally,new(8,7),11,""),
                new(Kind.Chest,new(17,-5),18,""),
                new(Kind.Marker,new(-20,11),23,""),
                new(Kind.Chest,new(11,-25),27,""),
                new(Kind.Enemy,new(32,-6),33,"マンティコア",0,100,Rotation:-1.7f),
                new(Kind.Exit,new(28,22),36,""),
                new(Kind.Return,new(-22,-30),37,"")]);
            s.Marks.Add(new(-20,11));
            s.Cast = s.Focus = s.Contacts[0];
            var centers = new Vector2[9];
            bool log = false;
            int visible = -1;
            void Frame()
            {
                ImGui.NewFrame();
                if (log) ImGui.LogToClipboard();
                using (fonts.Push(Storage.LanguageIndex(storage.Config.Language))) panel.Draw(FontProxy.Faces[0]);
                if (log) ImGui.LogFinish();
                ImGui.Render();
                var bar = ctx.TabBars.Buf[0];
                for (int i = 0; i < bar.Tabs.Size; ++i)
                {
                    var tab = bar.Tabs[i];
                    centers[i] = new(bar.BarRect.Min.X + tab.Offset + tab.Width*.5f, (bar.BarRect.Min.Y+bar.BarRect.Max.Y)*.5f);
                    if (tab.ID == bar.VisibleTabId) visible = i;
                }
                Check(bar.Tabs.Size == centers.Length, "9 tabs");
                Check(ImGui.GetDrawData().TotalVtxCount > 0, "render");
            }
            void Click(Vector2 p)
            {
                io.AddMousePosEvent(p.X,p.Y); Frame();
                io.AddMouseButtonEvent(0,true); Frame();
                io.AddMouseButtonEvent(0,false); Frame(); Frame();
            }
            void Capture(string name) => Renderer.Snapshot(Path.Combine(output,name+".png"), textures);
            Frame(); Frame(); Frame();
            for (int lang = 0; lang < 7; ++lang)
            {
                Check(storage.Config.Language == StandardPluginTabs.Languages[lang].Code, "selected UI language");
                Frame(); Frame();
                for (int tab = 0; tab < centers.Length; ++tab)
                {
                    Click(centers[tab]);
                    Check(visible == tab, $"UI {lang}/{tab} selected {visible}");
                    if (lang == 0 || tab == 6 || (lang == 2 && tab == 0)) Capture($"ui-{lang}-{tab}");
                    if (tab == 6)
                    {
                        CommandChecks.Verify(lang, Click, () =>
                        {
                            panel.Ready = false;
                            log = true;
                            Frame();
                            log = false;
                            panel.Ready = true;
                        }, Check);
                        Check(panel.Open && !panel.SettingsRequested && visible == 6 &&
                            storage.Config.AutoHud && s.Marks.Count == 1, "copy only");
                    }
                }
                Click(centers[7]);
                CommandChecks.SelectLanguage((lang + 1) % 7, Click);
                Check(changes == lang + 1, "language callback");
            }
            Check(storage.Config.Language == "ja", "back to Japanese");
            panel.SettingsRequested = true;
            Frame(); Frame(); Frame();
            Check(visible == 5 && !panel.SettingsRequested, "open configuration");
            Click(new(418,110));
            Check(!storage.Config.AutoHud, "disable automatic HUD");
            Click(new(418,110));
            Check(storage.Config.AutoHud, "enable automatic HUD");
            Click(centers[2]);
            Click(new(503,142));
            foreach (char c in "ミミック") io.AddInputCharacter(c);
            Frame(); Frame();
            var matches = (System.Collections.ICollection)typeof(DeepDelver.Panel)
                .GetField("matches", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(panel)!;
            Check(matches.Count == 1, "deduplicated search");
            Click(centers[0]);
            Click(new(457,539));
            Check(s.Marks.Count == 2, "hazard button");
            Click(new(532,539));
            Check(s.Marks.Count == 1, "undo button");
            Click(centers[4]);
            Click(new(510,172));
            Capture("selected");
            Click(new(464,410));
            var baseline = typeof(DeepDelver.Panel).GetField("reference", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(panel);
            Check(baseline is Run, "reference run");
            Click(new(505,193));
            Capture("compare");
            Click(centers[0]);
            panel.Reset();
            Frame(); Frame();
            Capture("ready");
            Click(centers[5]);
            Click(new(417,245));
            Check(!storage.Config.ThreatMarkers && storage.Config.ThreatOverlay, "markers independent");
            Click(new(417,245));
            Click(new(418,281));
            Check(storage.Config.ThreatMarkers && !storage.Config.ThreatOverlay, "overlay independent");
            Click(new(418,281));
            Click(new(418,425));
            Frame(); Frame();
            Capture("threat-settings");
            Check((bool)typeof(DeepDelver.Panel).GetField("showSample", BindingFlags.Instance|BindingFlags.NonPublic)!
                .GetValue(panel)!, "preview outside duty");
            Click(centers[0]);
            Add("Threat overlay", ThreatChecks.Render(storage, live, fonts, Capture));
            CommandChecks.CheckLayouts(fonts, Check);
            Console.WriteLine("Native rendering: 63 tab/language combinations, 35 copy clicks, 7 language switches, settings callback, 4 CJK font faces.");
        }
        finally
        {
            ImGui.DestroyContext(ctx);
            FontProxy.Release();
            if (Directory.Exists(testRoot)) Directory.Delete(testRoot, true);
        }
    }
}
