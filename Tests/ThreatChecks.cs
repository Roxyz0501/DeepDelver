using System.Numerics;
using System.Reflection;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;
using Roxyz0501.Dalamud.CommonUi;

namespace DeepDelver;

internal static class ThreatChecks
{
    public static int Logic()
    {
        int n = 0;
        void Check(bool pass, string name)
        {
            if (!pass) throw new InvalidOperationException(name);
            ++n;
        }
        var origin = new Vector2(-111, 100);
        var size = new Vector2(1024,768);
        foreach (var p in new Vector2[] { new(-112, 500), new(913,500), new(450,99), new(0,868),
            new(float.NaN,150), new(5,float.PositiveInfinity) })
            Check(!Panel.Place(p,origin,size,15,[],out _), "offscreen suppression");
        var placed = new Vector2[12];
        var target = new Vector2(400,400);
        for (int i = 0; i < placed.Length; ++i)
        {
            Check(Panel.Place(target,origin,size,15,placed.AsSpan(0,i),out placed[i]), "spread nearby numbers");
            for (int j = 0; j < i; ++j)
                Check(Vector2.Distance(placed[i],placed[j]) >= 35, "non-overlap");
        }
        Check(placed[0].X == 400 && placed[0].Y < 400, "absolute placement");
        foreach (var c in new[] {origin,origin+size-Vector2.One,new Vector2(912,100),new Vector2(-111,867)})
            Check(Panel.Place(c,origin,size,15,[],out var p) && p.X >= -92 && p.X <= 894 &&
                p.Y >= 119 && p.Y <= 849, "edge inset");
        Check(!Panel.Place(target,origin,new(25),15,[],out _), "tiny viewport");
        var root = Path.Combine(AppContext.BaseDirectory, $"pre-markers-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var file = Path.Combine(root,"settings.json");
            string original = """{"Version":1,"Language":"ja","ShowEnemies":false,"Range":61,"Notes":{"1/10":"keep"}}""";
            File.WriteAllText(file,original);
            using (var old = new Storage(root,"English","fr"))
            {
                var c = old.Config;
                Check(c.ThreatMarkers && c.ThreatOverlay && c.ThreatLimit == 4 && c.Range == 61 &&
                    c.Language == "ja" && !c.ShowEnemies && c.Notes["1/10"] == "keep", "upgrade defaults");
                c.ThreatMarkers = false;
                c.ThreatLimit = 6;
                c.ThreatX = 73;
                c.ThreatY = 66;
                old.Changed();
                Check(File.ReadAllText(file) == original, "deferred marker setting");
            }
            using var reopened = new Storage(root,"English","en");
            Check(reopened.Config is { ThreatMarkers:false, ThreatOverlay:true, ThreatLimit:6,
                ThreatX:73, ThreatY:66, Language:"ja" }, "logout and reopen");
            Check(!new Config {ThreatLimit=7}.Valid() && !new Config {ThreatY=101}.Valid() &&
                !new Config {ThreatX=-1}.Valid(), "reject invalid settings");
        }
        finally { Directory.Delete(root, true); }
        return n;
    }

    // Synthetic actors, screen points and nameplates. No camera or game session is needed.
    public static int Render(Storage storage, Live live, Fonts fonts, Action<string> capture)
    {
        int checks = 0, projects = 0;
        void Check(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException("Overlay " + label);
            checks++;
        }
        var cfg = storage.Config;
        cfg.AutoHud = cfg.ThreatMarkers = cfg.ThreatOverlay = true;
        var points = new Vector2[] { new(606,382), new(798,245), new(492,174) };
        bool Project(Vector3 world, out Vector2 screen)
        {
            ++projects;
            screen = points[(int)world.X];
            return world.Y > 1;
        }
        var panel = new Panel(storage,live,()=>{},_=>{},Project) { Ready = true };
        panel.Trip.Observe(4,79,false,0,DateTimeOffset.UnixEpoch);
        panel.Trip.Observe(4,79,false,79000,DateTimeOffset.UnixEpoch);
        panel.NewFloor();
        var s = panel.Survey;
        s.Hp = 81; s.Threats = 1;
        string Name(uint id) => live.Enemies().Single(e => e.Id == id).Name;
        Contact[] mobs = [
            new(Kind.Enemy,new(-6,-7),9,Name(2566),2566,64,true,true,"怨念",1.8f,true,true,.7f,4001,0),
            new(Kind.Enemy,new(15,-10),18,Name(5470),5470,100,ObjectId:4002,Slot:1),
            new(Kind.Enemy,new(-21,-18),28,Name(4981),4981,100,ObjectId:4003,Slot:2)];
        s.Contacts.AddRange(mobs);
        s.Focus = s.Cast = mobs[0];
        IBattleNpc MockMob(Contact enemy)
        {
            var mob = DispatchProxy.Create<IBattleNpc, HostProxy>();
            ((HostProxy)(object)mob).Call = (method, _) => method switch
            {
                "get_GameObjectId" => enemy.ObjectId, "get_NameId" => enemy.NameId, "get_IsDead" => false,
                "get_IsTargetable" => true, "get_StatusFlags" => StatusFlags.Hostile,
                "get_Position" => new Vector3(enemy.Slot,0,0), "get_HitboxRadius" => 1f,
                _ => throw new NotSupportedException(method)
            };
            return mob;
        }
        var actors = mobs.Select(MockMob).ToArray();
        var table = DispatchProxy.Create<IObjectTable, HostProxy>();
        ((HostProxy)(object)table).Call = (method, args) => method switch
        {
            "get_Length" => actors.Length, "get_Item" => actors[(int)args[0]!],
            _ => throw new NotSupportedException(method)
        };
        s.Dangers.Begin();
        foreach (var mob in mobs) s.Dangers.Add(mob);
        s.Dangers.Finish();
        s.Dangers.Refresh(table,true);
        Check(s.Dangers.NumberOf(4001) == 1 && s.Dangers.NumberOf(4003) == 3 &&
            s.Dangers.NumberOf(0) == 0 && s.Dangers.NumberOf(123) == 0, "radar numbers");
        int Frame(bool plates = false)
        {
            projects = 0;
            ImGui.NewFrame();
            using (fonts.Push(Storage.LanguageIndex(cfg.Language)))
            {
                if (plates)
                {
                    ImGui.PushFont(FontProxy.Faces[0]);
                    var draw = ImGui.GetBackgroundDrawList();
                    for (int i = 0; i < 3; i++)
                    {
                        var p = points[i]+new Vector2(0,7);
                        draw.AddText(p-new Vector2(ImGui.CalcTextSize(mobs[i].Name).X/2,0), 0xffb9c9da, mobs[i].Name);
                        draw.AddRectFilled(p+new Vector2(-49,21),p+new Vector2(49,25),0xff3c3432,2);
                        draw.AddRectFilled(p+new Vector2(-49,21),p+new Vector2(-49+mobs[i].Hp*.98f,25),0xff5c64cc,2);
                    }
                    ImGui.PopFont();
                }
                panel.Draw(FontProxy.Faces[0]);
            }
            ImGui.Render();
            return ImGui.GetDrawData().TotalVtxCount;
        }
        foreach (var (code,_) in StandardPluginTabs.Languages)
        {
            cfg.Language = code;
            Frame(); Frame();
            Check(Frame(true)>0 && projects==3, code + " full display");
            if (code is "ja" or "de" or "ko") capture("threats-"+code);
        }
        cfg.Language = "ja";
        Frame(); Frame();
        int all = Frame();
        cfg.ThreatLimit = 1;
        Frame(); Frame();
        Check(Frame() < all && projects == 3, "card limit leaves markers");
        cfg.ThreatMarkers = false;
        s.Dangers.Refresh(table,false);
        Frame();
        Check(projects == 0, "no projection when disabled");
        cfg.ThreatOverlay = false;
        Frame(); Check(projects==0, "disabled");
        cfg.ThreatMarkers = true;
        Frame(); Check(projects==0, "no uninitialized positions");
        s.Dangers.Refresh(table,true);
        Frame(); Check(projects==3, "markers only");
        cfg.ThreatOverlay = true;
        int before = Frame();
        points[2] = new(float.NaN,0);
        Check(Frame() < before && projects==3, "invalid projection skipped");
        cfg.AutoHud = false;
        Frame(); Check(projects==0, "master off");
        cfg.AutoHud = true;
        panel.Ready = false;
        Frame(); Check(projects==0, "loading");
        panel.Ready = true;
        panel.Trip.Finish(true);
        Frame(); Check(projects==0, "clear");
        panel.NewFloor();
        Check(s.Dangers.Count == 0, "floor change");
        return checks;
    }
}
