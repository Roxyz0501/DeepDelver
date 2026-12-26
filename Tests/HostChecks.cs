using System.Numerics;
using System.Reflection;
using System.Text.Json;
using Dalamud.Game;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.Command;
using Dalamud.Game.DutyState;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Interface;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Lumina.Excel;
using TerritoryType = Lumina.Excel.Sheets.TerritoryType;

namespace DeepDelver;

// Minimal, strict fakes. An unexpected service call is a test failure.
public class HostProxy : DispatchProxy
{
    internal Func<string, object?[], object?>? Call;
    protected override object? Invoke(MethodInfo? method, object?[]? args) =>
        Call!(method!.Name, args ?? []);
}

internal static class HostChecks
{
    private static T Mock<T>(Func<string, object?[], object?>? handler = null) where T : class
    {
        var proxy = DispatchProxy.Create<T, HostProxy>();
        ((HostProxy)(object)proxy).Call = handler ?? ((name, _) => throw new NotSupportedException($"{typeof(T).Name}.{name}"));
        return proxy;
    }

    private static T Field<T>(object obj, string name) =>
        (T)obj.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(obj)!;

    public static int Run()
    {
        var count = 0;
        void Check(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException("Host: " + reason);
            count++;
        }
        Scan(Check);
        var root = Path.Combine(AppContext.BaseDirectory, $"host-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try { Lifecycle(root, Check); }
        finally { Directory.Delete(root, true); }
        return count;
    }

    private static void Scan(Action<bool, string> check)
    {
        var nameReads = 0;
        SeString Name(ulong id) { nameReads++; return $"NPC {id}"; }

        // The test data has no game pointers. Each property is supplied individually.
        IBattleNpc Actor(ulong id, float x, bool hostile = true, bool dead = false, bool targetable = true,
            bool cast = false, bool aimed = false, uint hp = 1, uint max = 3,
            uint? nameId = null, ushort? slot = null, float radius = 1.25f, float height = 0) =>
            Mock<IBattleNpc>((name, _) => name switch
            {
                "get_ObjectKind" => id is 1 or 2 ? ObjectKind.Pc : ObjectKind.BattleNpc,
                "get_GameObjectId" => id,
                "get_ObjectIndex" => slot ?? (ushort)id,
                "get_HitboxRadius" => radius,
                "get_Position" => new Vector3(x, height, 0),
                "get_Rotation" => 0.75f,
                "get_IsDead" => dead,
                "get_IsTargetable" => targetable,
                "get_NameId" => nameId ?? (uint)id,
                "get_Name" => Name(nameId ?? (uint)id),
                "get_MaxHp" => max,
                "get_CurrentHp" => hp,
                "get_StatusFlags" => hostile ? StatusFlags.Hostile : (StatusFlags)0,
                "get_TargetObjectId" => aimed ? 1UL : 0UL,
                "get_IsCasting" => cast,
                "get_IsCastInterruptible" => true,
                "get_CastActionId" => 99u,
                "get_CastTargetObjectId" => aimed ? 1UL : 0UL,
                "get_TotalCastTime" => 4.5f,
                "get_CurrentCastTime" => aimed ? .5f : 4f,
                _ => throw new NotSupportedException(name)
            });
        static IGameObject Point(uint id, float x, bool available = true, ObjectKind kind = ObjectKind.EventObj) =>
            Mock<IGameObject>((name, _) => name switch
            {
                "get_BaseId" => id,
                "get_ObjectKind" => kind,
                "get_Position" => new Vector3(x, 2, 0),
                "get_IsTargetable" => available,
                _ => throw new NotSupportedException(name)
            });
        var player = Actor(1, 0);
        IBattleNpc? selected = Actor(4, 5, cast: true);
        var entries = new List<IGameObject>
        {
            player, Actor(2, 3), Actor(3, 2, cast: true, aimed: true), selected,
            Actor(5, 1, false), Actor(6, 1, dead: true), Actor(7, 1, targetable: false),
            Actor(8, float.NaN), Actor(9, 46),
            Point(2007187, 45), Point(2014756, 13), Point(2007543, 7),
            Point(2007192, 15), Point(2007193, 1, false), Point(0, 4, kind: ObjectKind.Treasure),
            Point(0, 2, false, ObjectKind.Treasure), Point(42, 1)
        };
        var scans = 0;
        var table = Mock<IObjectTable>((name, _) =>
        {
            if (name != "GetEnumerator") throw new NotSupportedException(name);
            scans++;
            return entries.GetEnumerator();
        });
        var targets = Mock<ITargetManager>((name, _) => name == "get_Target" ? selected : throw new NotSupportedException(name));
        var data = Mock<IDataManager>();
        var cfg = new Config { Range = 45 };
        var survey = new Survey();
        // Preload one synthetic action to exercise casting logic without opening game sheets.
        Field<Dictionary<uint, string>>(survey, "actions")[99] = "Test cast";
        survey.Move(new(3, 4), true);
        survey.Mark();
        survey.Mark();
        survey.Scan(table, data, targets, player, cfg);
        check(scans == 1 && nameReads == 2, "one table traversal; reject invalid and filtered actors before name access");
        check(survey.Hp == 34 && survey.Facing == .75f && survey.Origin == Vector2.Zero, "player information");
        check(Survey.Health(Actor(1, 0, max: 0)) == -1 && Survey.Health(Actor(1, 0, hp: 5)) == 100, "HP bounds");
        check(survey.Focus is { NameId: 4, Targeted: true, Hp: 34 }, "selected target takes priority over nearer NPC");
        check(survey.Cast is { NameId: 3, Interrupt: true, Aimed: true, Seconds: 4, Cast: "Test cast" }, "cast aimed at player takes priority");
        check(survey.Threats == 1 && survey.Chests == 2 && survey.Contacts.Count == 9, "contact totals");
        foreach (var kind in new[] { Kind.Exit, Kind.Return, Kind.Ally, Kind.Hoard, Kind.Marker })
            check(survey.Contacts.Count(c => c.Kind == kind) == 1, $"one {kind}");
        check(survey.Contacts.All(c => c.Distance <= 45) && survey.Contacts[^1].Distance == 45, "range includes edge");
        check(survey.Contacts.OrderBy(c => c.Distance).SequenceEqual(survey.Contacts), "nearest first");
        survey.Scan(table, data, targets, player, cfg);
        check(scans == 2 && nameReads == 2 && survey.Marks.Count == 1, "cached names, no duplicate markers");
        cfg.ShowEnemies = cfg.ShowChests = cfg.ShowTrail = false;
        survey.Scan(table, data, targets, player, cfg);
        check(survey.Focus == null && survey.Cast?.NameId == 3 && survey.Chests == 0, "casts without enemy list");
        check(survey.Trail.Count == 0 && survey.Contacts.Count == 4, "hide trail, enemies, coffers, hoards");
        cfg.ShowCasts = false;
        cfg.Range = 3;
        survey.Scan(table, data, targets, player, cfg);
        check(survey.Cast == null && survey.Contacts is [{ Kind: Kind.Ally }], "no stale cast or distant markers");
        cfg.ShowEnemies = true;
        survey.Scan(table, data, targets, player, cfg);
        check(survey.Focus is { NameId: 3, Targeted: false } && survey.Cast == null, "nearest fallback, casts off");
        survey.Clear();
        check(survey.Marks.Count == 0 && survey.Contacts.Count == 0 && survey.Focus == null, "floor reset");

        // Two copies of the same enemy swap distance and enumeration order. Their badges
        // must be tied to the live instances, independently of the shared advice row.
        const uint mimic = 2566, hornet = 4981;
        const ulong near = 0x10000000B, far = 0x20000000B;
        var dangers = survey.Dangers;
        void Sample(params IBattleNpc[] actors)
        {
            int before = scans;
            entries.Clear();
            entries.Add(player);
            entries.AddRange(actors);
            survey.Scan(table, data, targets, player, cfg);
            check(scans == before + 1, "danger scan shares the object traversal");
        }

        cfg = new Config { Range = 30 };
        check(cfg.AutoHud && cfg.ThreatMarkers && cfg.ThreatOverlay, "danger warnings default on");
        selected = null;
        var a = Actor(near, 4, nameId: mimic, slot: 12);
        var b = Actor(far, 30, nameId: mimic, slot: 19);
        var ordinary = Actor(14, 1);
        Sample(b, ordinary, Actor(15, 3, dead: true, nameId: hornet), a,
            Actor(16, 2, hostile: false, nameId: hornet), Actor(17, 31, nameId: hornet),
            Actor(18, 1, targetable: false, nameId: hornet), Actor(20, float.NaN, nameId: hornet),
            Actor(0, 1, nameId: hornet, slot: 25), Actor(0xE0000000, 2, nameId: hornet, slot: 26));
        check(dangers.Count == 2 && dangers[0].Enemy is { ObjectId: near, Slot: 12, Targeted: false } &&
            dangers[1].Enemy is { ObjectId: far, Slot: 19, Distance: 30 }, "eligible nearby enemies without a target");
        check(dangers[0].Enemy.Name == dangers[1].Enemy.Name && dangers[0].Number > 0 &&
            dangers[1].Number > 0 && dangers[0].Number != dangers[1].Number, "unique badges for same-name enemies");
        var numberA = dangers[0].Number;
        var numberB = dangers[1].Number;
        a = Actor(near, 21, nameId: mimic, slot: 12);
        b = Actor(far, 2, nameId: mimic, slot: 19);
        Sample(a, b);
        check(dangers[0].Enemy.ObjectId == far && dangers[0].Number == numberB &&
            dangers[1].Enemy.ObjectId == near && dangers[1].Number == numberA, "badges survive a distance swap");
        selected = a;
        Field<Dictionary<uint, string>>(survey, "actions")[99] = "Test cast";
        var aimed = Actor(21, 27, cast: true, aimed: true, nameId: hornet);
        Sample(b, aimed, a);
        check(dangers.Count == 3 && dangers[0].Number == numberA && dangers[0].Enemy.Targeted &&
            dangers[1].Enemy.Aimed && dangers[2].Number == numberB, "target then aimed cast before nearest idle enemy");
        selected = null;
        Sample(b, Actor(22, 19, aimed: true, nameId: hornet));
        check(dangers[0].Enemy.Aggro && dangers[1].Number == numberB, "attacker precedes idle enemy");
        Sample(b, Actor(23, 19, cast: true, nameId: hornet));
        check(dangers[0].Enemy.Cast == "Test cast" && dangers[1].Number == numberB, "caster precedes idle enemy");
        Sample(b, Actor(24, 6, nameId: hornet, slot: 12));
        check(dangers.Count == 2 && dangers[0].Number == numberB &&
            dangers[1].Enemy is { ObjectId: 24, NameId: hornet, Slot: 12 }, "slot reuse replaces stale enemy and advice");
        Sample(Actor(far, 2, dead: true, nameId: mimic, slot: 19), ordinary);
        check(dangers.Count == 0, "death and despawn remove warnings");

        cfg.ShowCasts = cfg.ShowEnemies = cfg.ShowTips = false;
        cfg.ThreatMarkers = false;
        Sample(b, ordinary);
        check(dangers.Count == 1 && survey.Contacts.Count == 0 && survey.Focus == null,
            "advice only, independent of radar and HUD tips");
        cfg.ThreatMarkers = true;
        cfg.ThreatOverlay = false;
        Sample(a);
        check(dangers.Count == 1 && dangers[0].Enemy.ObjectId == near, "marker only");
        cfg.ThreatMarkers = false;
        Sample(a);
        check(dangers.Count == 0, "both displays disabled");
        cfg.ThreatMarkers = cfg.ThreatOverlay = true;
        cfg.AutoHud = false;
        Sample(a);
        check(dangers.Count == 0, "master HUD disabled while panel is open");
        cfg.AutoHud = true;
        Sample(a);
        check(dangers.Count == 1, "resume without targeting");

        // The fast update only looks at the slot identified by the previous scan.
        // Simulate the client replacing the occupant without notifying the plugin.
        IGameObject? current = a;
        int reads = 0, length = 13;
        var slots = Mock<IObjectTable>((method, args) =>
        {
            if (method == "get_Length") return length;
            if (method != "get_Item" || (int)args[0]! != 12) throw new NotSupportedException(method);
            ++reads;
            return current;
        });
        dangers.Refresh(slots, markers: true);
        var badge = dangers[0];
        check(reads == 1 && badge.Valid && badge.Head.X == 21 && badge.Head.Y > 0,
            "project a height above the current occupant");
        current = Actor(near, 8, nameId: mimic, slot: 12, height: 4);
        dangers.Refresh(slots, markers: true);
        check(reads == 2 && dangers[0].Valid && dangers[0].Head.X == 8 && dangers[0].Head.Y > 4 &&
            dangers[0].Number == badge.Number, "follow a moving target without renumbering or re-enumeration");
        current = Actor(near, 8, nameId: mimic, slot: 12, radius: float.NaN);
        dangers.Refresh(slots, markers: true);
        check(dangers[0].Valid && float.IsFinite(dangers[0].Head.Y), "non-finite radius fallback");
        foreach (var invalid in new IGameObject?[]
        {
            null, Point(2007187, 8), Actor(far, 8, nameId: mimic, slot: 12),
            Actor(near, 8, nameId: hornet, slot: 12), Actor(near, 8, dead: true, nameId: mimic, slot: 12),
            Actor(near, 8, targetable: false, nameId: mimic, slot: 12),
            Actor(near, 8, hostile: false, nameId: mimic, slot: 12),
            Actor(near, float.PositiveInfinity, nameId: mimic, slot: 12),
            Actor(near, 8, nameId: mimic, slot: 12, height: float.NaN)
        })
        {
            current = a;
            dangers.Refresh(slots, markers: true);
            check(dangers[0].Valid, "recover after transient disappearance");
            current = invalid;
            dangers.Refresh(slots, markers: true);
            check(!dangers[0].Valid, "suppress empty, changed, invalid or dead occupant");
        }
        current = a;
        dangers.Refresh(slots, markers: false);
        check(dangers[0].Valid && dangers[0].Head == Vector3.Zero, "overlay only validates the occupant");
        length = 12;
        int previousReads = reads;
        dangers.Refresh(slots, markers: true);
        check(!dangers[0].Valid && reads == previousReads, "no out-of-range lookup after table shrinks");
        survey.HideContacts();
        dangers.Refresh(slots, markers: true);
        check(reads == previousReads, "hidden markers do not query objects");
        check(dangers.Count == 0, "hiding contacts drops stale warnings");
        Sample(a);
        survey.Clear();
        check(dangers.Count == 0, "changing floors drops stale warnings");

        var crowd = Enumerable.Range(1, 30).Select(i => Actor((ulong)(100 + i), i, nameId: mimic)).ToArray();
        selected = crowd[^1];
        Sample(crowd);
        check(dangers.Count == 24 && dangers[0].Enemy is { ObjectId: 130, Targeted: true },
            "limit keeps a distant target even when encountered last");
        check(Enumerable.Range(0, dangers.Count).Select(i => dangers[i].Number).Distinct().Count() == 24,
            "no duplicate badges in a crowd");
        Sample();
        check(dangers.Count == 0, "empty scan after crowd");
    }

    private static void Lifecycle(string root, Action<bool, string> check)
    {
        var events = new Dictionary<string, Delegate>();
        var messages = new List<string>();
        using var shutdown = new CancellationTokenSource();
        using var unload = new CancellationTokenSource();
        CommandInfo? command = null;
        int fonts = 0, released = 0, conditionReads = 0, removals = 0;
        object? Event(string method, object?[] args)
        {
            if (method.StartsWith("add_")) events.Add(method[4..], (Delegate)args[0]!);
            else if (method.StartsWith("remove_"))
                check(events.Remove(method[7..], out var handler) && handler.Equals(args[0]), "remove " + method[7..]);
            else throw new NotSupportedException(method);
            return null;
        }
        var atlas = Mock<IFontAtlas>((method, _) =>
        {
            if (method != "NewDelegateFontHandle") throw new NotSupportedException(method);
            fonts++;
            return Mock<IFontHandle>((name, _) =>
            {
                if (name != "Dispose") throw new NotSupportedException(name);
                released++;
                return null;
            });
        });
        var ui = Mock<IUiBuilder>((name, args) => name == "get_FontAtlas" ? atlas : Event(name, args));
        var pi = Mock<IDalamudPluginInterface>((name, _) => name switch
        {
            "get_UiBuilder" => ui, "get_UiLanguage" => "de", "GetPluginConfigDirectory" => root,
            _ => throw new NotSupportedException(name)
        });
        var client = Mock<IClientState>((name, args) => name switch
        {
            "get_ClientLanguage" => ClientLanguage.Japanese, "get_IsLoggedIn" => true, _ => Event(name, args)
        });
        var chat = Mock<IChatGui>((name, args) =>
        {
            if (name != "Print") throw new NotSupportedException(name);
            messages.Add((string)args[0]!);
            return null;
        });
        var commands = Mock<ICommandManager>((name, args) =>
        {
            check((string?)args[0] == "/ddv", "command name");
            if (name == "AddHandler")
            {
                if (command != null) return false;
                command = (CommandInfo)args[1]!;
                return true;
            }
            if (name != "RemoveHandler") throw new NotSupportedException(name);
            command = null;
            removals++;
            return true;
        });
        var lifecycle = Mock<IGameLifecycle>((name, _) => name switch
        {
            "get_GameShuttingDownToken" => shutdown.Token, "get_DalamudUnloadingToken" => unload.Token,
            _ => throw new NotSupportedException(name)
        });
        var failRead = false;
        var warnings = 0;
        var log = Mock<IPluginLog>((name, _) =>
        {
            if (name != "Warning") throw new NotSupportedException(name);
            warnings++;
            return null;
        });
        var condition = Mock<ICondition>((name, _) =>
        {
            if (name != "get_Item") throw new NotSupportedException(name);
            conditionReads++;
            if (failRead) throw new IOException("Synthetic read failure");
            return false; // Never enter a live director in this synthetic host.
        });
        var data = Mock<IDataManager>((name, _) => name == "get_Excel" ? null : throw new NotSupportedException(name));
        var framework = Mock<IFramework>(Event);
        var duty = Mock<IDutyState>(Event);
        using var plugin = new Plugin(pi, commands, framework, client, chat, lifecycle, log,
            condition, duty, Mock<IObjectTable>(), Mock<ITargetManager>(), data, Mock<IGameInventory>(), Mock<IGameGui>());
        var panel = Field<Panel>(plugin, "panel");
        var settingsFile = Path.Combine(root, "settings.json");
        var update = (IFramework.OnUpdateDelegate)events["Update"];
        var draw = (Action)events["Draw"];
        check(events.Count == 6 && command?.HelpMessage == Loc.Get(0, "Command"), "event and localized command registration");
        check(fonts == 4 && released == 0, "font handles created");
        for (int i = 0; i < 1_000; i++) { update(framework); draw(); }
        check(conditionReads > 0 && !panel.Ready && messages.Count == 0, "idle frames without object, sheet or chat access");
        check(!Directory.EnumerateFileSystemEntries(root).Any(), "idle frames do not write");
        void Command(string args) => command!.Handler("/ddv", args);
        Command("mark");
        check(messages.Count == 1 && messages[0] == Loc.Get(0, "Wait"), "outside dungeon marker feedback");
        Command("");
        var readsBeforeFailure = conditionReads;
        failRead = true;
        // Advance the plugin's retry gate without sleeping or changing the system clock.
        var nextRead = typeof(Plugin).GetField("nextRead", BindingFlags.NonPublic | BindingFlags.Instance)!;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            nextRead.SetValue(plugin, 0L);
            update(framework);
        }
        check(conditionReads == readsBeforeFailure + 3 && warnings == 1, "three failures stop polling and log once");
        check(messages.Count == 2 && messages[1] == Loc.Get(0, "Paused"), "single localized pause notification");
        failRead = false;
        Command("config");
        update(framework);
        check(panel.Open && panel.SettingsRequested && conditionReads == readsBeforeFailure + 4, "config command re-enables polling");
        panel.SettingsRequested = false;
        Command("");
        Command("");
        check(panel.Open, "command opens");
        Command("");
        check(!panel.Open, "command closes");
        ((Action)events["OpenMainUi"])();
        check(panel.Open, "main UI callback");
        ((Action)events["OpenConfigUi"])();
        check(panel.SettingsRequested, "config UI callback");
        panel.Ready = true;
        Command(" MARK ");
        check(panel.Survey.Marks.Count == 1, "marker in dungeon");
        Command("undo");
        check(panel.Survey.Marks.Count == 0, "undo marker");
        Command("hud");
        check(!File.Exists(settingsFile), "deferred settings write");
        var now = DateTimeOffset.UtcNow;
        panel.Trip.Observe(2, 21, false, 0, now);
        panel.Trip.Observe(2, 22, true, 13000, now.AddSeconds(13));
        var logout = (IClientState.LogoutDelegate)events["Logout"];
        logout(0, 0);
        Config Read() => JsonSerializer.Deserialize<Config>(File.ReadAllBytes(settingsFile))!;
        Run[] Runs() => Directory.GetFiles(Path.Combine(root, "runs"), "*.json", SearchOption.AllDirectories)
            .Select(path => JsonSerializer.Deserialize<Run>(File.ReadAllBytes(path))!).ToArray();
        check(Read() is { Language: "ja", AutoHud: false }, "logout flushes language and settings");
        check(!panel.Ready && Runs() is [{ Dungeon: 2, First: 21, Last: 22, Cleared: false, Deaths: 1, Seconds: 13 }],
            "logout records incomplete set");
        panel.Trip.Observe(4, 90, false, 0, now.AddMinutes(1));
        typeof(Plugin).GetField("territory", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(plugin, 123u);
        var complete = (IDutyState.DutyCompletedDelegate)events["DutyCompleted"];
        IDutyStateEventArgs Completion(uint territory) => Mock<IDutyStateEventArgs>((name, _) => name == "get_TerritoryType"
            ? new RowRef<TerritoryType>(null!, territory) : throw new NotSupportedException(name));
        complete(Completion(999));
        check(!panel.Trip.Completed, "ignore unrelated completion");
        complete(Completion(123));
        complete(Completion(123));
        check(Runs().Count(run => run.Cleared && run.Last == 90) == 1, "duty completion recorded once");
        Command("hud");
        shutdown.Cancel();
        check(events.Count == 0 && command == null && removals == 1, "shutdown unregisters callbacks and command");
        check(Read().AutoHud && Runs().Length == 2, "shutdown persists settings without duplicating run");
        unload.Cancel();
        plugin.Dispose();
        plugin.Dispose();
        update(framework);
        draw();
        logout(0, 0);
        check(fonts == released && removals == 1 && Runs().Length == 2, "idempotent cleanup and late callbacks");
    }
}
