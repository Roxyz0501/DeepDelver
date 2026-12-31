using System.Numerics;
using Dalamud.Bindings.ImGui;
using Roxyz0501.Dalamud.CommonUi;
using static DeepDelver.Route;

namespace DeepDelver;

internal delegate bool ProjectPoint(Vector3 world, out Vector2 screen);

internal sealed partial class Panel(Storage storage, Live live, Action languageChanged, Action<Bags> check,
    ProjectPoint? project = null)
{
    internal bool Open, SettingsRequested, Ready;
    internal Expedition Trip = new();
    internal readonly Survey Survey = new();
    private Config C => storage.Config;
    private int L => Storage.LanguageIndex(C.Language);
    private string T(string key) => Loc.Get(L, key);
    private static readonly Vector4 Mint = new(.39f, .96f, .82f, 1);
    private static readonly Vector4 Gold = new(1, .79f, .39f, 1);
    private static readonly Vector4 Red = new(1, .45f, .42f, 1);
    private static readonly Vector4 Blue = new(.49f, .8f, 1, 1);
    private static readonly Vector4 Muted = new(.7f, .76f, .82f, 1);
    private static readonly Vector4 Ink = new(.049f, .086f, .123f, .97f);
    private static uint Color(Vector4 v) => ImGui.ColorConvertFloat4ToU32(v);
    private ImFontPtr gameFont;
    private bool recenter, held;
    private int dungeon = 1, end = 10, page;
    private Run? selected, reference;
    private readonly bool[] readyList = new bool[3];
    private readonly Bags bags = new();
    private readonly StandardPluginCommands commandsTab = new(CommandCatalog.Rows);
    internal void Reset() { Trip = new(); Ready = false; Survey.Clear(); Array.Clear(readyList); }
    internal void Logout() { Open = false; bags.Available = null; selected = reference = null; page = 0; }
    internal void NewFloor()
    {
        Survey.Clear();
        dungeon = live.Dungeon;
        end = End(live.Floor);
    }

    private void Label(string text, Vector4? color = null, bool game = false, bool wrap = false)
    {
        if (game) ImGui.PushFont(gameFont);
        if (color != null) ImGui.PushStyleColor(ImGuiCol.Text, color.Value);
        if (wrap) ImGui.PushTextWrapPos(0);
        ImGui.TextUnformatted(text);
        if (wrap) ImGui.PopTextWrapPos();
        if (color != null) ImGui.PopStyleColor();
        if (game) ImGui.PopFont();
    }

    private void Section(string title)
    {
        ImGui.Spacing();
        Label(title, Gold);
        ImGui.Separator();
        ImGui.Spacing();
    }

    private bool Button(string key) => ImGui.Button($"{T(key)}###{key}");
    private void Tab(string key, Action body)
    {
        if (!ImGui.BeginTabItem($"{T(key)}###{key}")) return;
        try { ImGui.Spacing(); body(); }
        finally { ImGui.EndTabItem(); }
    }

    internal void Draw(ImFontPtr game)
    {
        gameFont = game;
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Ink);
        ImGui.PushStyleColor(ImGuiCol.TitleBgActive, new Vector4(.08f, .25f, .31f, 1));
        ImGui.PushStyleColor(ImGuiCol.Separator, new Vector4(.2f, .33f, .39f, 1));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(14, 12));
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(8, 5));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(9, 7));
        try
        {
            previewThreats = false;
            if (Ready && C.AutoHud)
            {
                if (!Trip.Completed) DrawDangers();
                Hud();
            }
            if (!Open) return;
            var view = ImGui.GetMainViewport();
            var size = Vector2.Min(view.WorkSize, new(960, 675));
            var space = view.WorkSize - size;
            ImGui.SetNextWindowPos(view.WorkPos + new Vector2(Math.Min(space.X, Math.Max(395, space.X*.5f)), space.Y*.5f),
                ImGuiCond.FirstUseEver);
            ImGui.SetNextWindowSize(size, ImGuiCond.FirstUseEver);
            ImGui.SetNextWindowSizeConstraints(new(680, 380), new(float.MaxValue));
            var visible = ImGui.Begin("Deep Delver###DeepDelver", ref Open);
            try
            {
                if (!visible) return;
                if (storage.Failed) Label(T("Failed"), Red, wrap:true);
                if (ImGui.BeginTabBar("###DDVTabs", ImGuiTabBarFlags.FittingPolicyScroll))
                {
                    try
                    {
                        Tab("Explore", Explore);
                        Tab("Guide", Plan);
                        Tab("Bestiary", Bestiary);
                        Tab("Stock", Items);
                        Tab("History", History);
                        if (SettingsRequested)
                            ImGui.GetCurrentContext().CurrentTabBar.NextSelectedTabId = ImGui.GetID("###Settings");
                        StandardPluginTabs.DrawStandardTrailingTabs(T("Settings"), "Settings", Settings,
                            T("Language"), Language, T("Support"), Support,
                            commandsLabel: StandardPluginCommands.Title(C.Language), drawCommands: Commands);
                    }
                    finally { ImGui.EndTabBar(); }
                }
            }
            finally { ImGui.End(); }
            if (previewThreats && !Ready && Open) DrawSampleThreat();
        }
        finally { ImGui.PopStyleVar(3); ImGui.PopStyleColor(3); }
    }

    private void Choose()
    {
        ImGui.SetNextItemWidth(Math.Min(365, ImGui.GetContentRegionAvail().X * .66f));
        ImGui.PushFont(gameFont);
        if (ImGui.BeginCombo("###Dungeon", live.DungeonName(dungeon)))
        {
            for (int d = 1; d <= 4; ++d)
                if (ImGui.Selectable($"{live.DungeonName(d)}###dd{d}", d == dungeon))
                {
                    dungeon = d;
                    end = Math.Min(end, Last(d));
                }
            ImGui.EndCombo();
        }
        ImGui.PopFont();
        if (Ready)
        {
            ImGui.SameLine();
            if (Button("Current")) { dungeon = live.Dungeon; end = End(live.Floor); }
        }
    }

    private void Prepare()
    {
        Section(T("Standby"));
        Label(T("Idle"), Muted, wrap:true);
        ImGui.Spacing();
        Choose();
        ImGui.Spacing();
        for (int i = 0; i < 3; ++i) ImGui.Checkbox($"{T("Ready" + (i+1))}###ready{i}", ref readyList[i]);
        ImGui.Spacing();
        if (Button("Check")) check(bags);
        Label(T("Bags"), Muted, wrap:true);
        if (bags.Available == false) Label(T("NoScan"), Red);
        if (bags.Available == true && ImGui.BeginTable("stock", 2, ImGuiTableFlags.RowBg))
        {
            for (int index = 3; index < Bags.Ids.Length; index++)
            {
                int i = index == 3 ? dungeon - 1 : index;
                ImGui.TableNextColumn();
                Label($"{bags.Counts[i],3}   {bags.Names[i]}", bags.Counts[i] > 0 ? Mint : Muted, true, true);
            }
            ImGui.EndTable();
        }
        Advice(dungeon, end);
        ImGui.Spacing();
        Label(T("HudHelp"), Muted, wrap:true);
    }

    private void Advice(int d, int set)
    {
        var boss = Boss(d, set);
        Section($"{T("Section")}  {set-9}–{set}    /    " + (boss == 0 ? T("Final") : $"{T("Boss")}  {boss}F"));
        Label(Guide.Tip(d, set, L), wrap:true);
        if (C.Notes.TryGetValue(Key(d, set), out var note)) Label(note, Mint, true, true);
    }

    private void Plan()
    {
        Choose();
        Section(T("Section"));
        for (int f = 10; f <= Last(dungeon); f += 10)
        {
            if (f % 50 != 10) ImGui.SameLine();
            float width = (ImGui.GetContentRegionAvail().X - (4 - ((f / 10 - 1) % 5)) * ImGui.GetStyle().ItemSpacing.X) /
                (5 - ((f / 10 - 1) % 5));
            if (end == f) ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(.05f, .44f, .4f, 1));
            bool clicked = ImGui.Button($"{f-9}–{f}###floor{f}", new Vector2(width, 0));
            if (end == f) ImGui.PopStyleColor();
            if (clicked) end = f;
        }
        Advice(dungeon, end);
        ImGui.Spacing();
        Label(T("Rule"), Muted, wrap:true);
        var budget = PerFloor(dungeon, end - 9, 3600, C.Reserve);
        Section($"{T("Plan")}    /    {T("Pace")}  {Time(budget)}");
        Slider("Reserve", C.Reserve, 0, 25, x => C.Reserve = x);
        Section(T("Note"));
        var key = Key(dungeon, end);
        string note = C.Notes.GetValueOrDefault(key, "");
        ImGui.PushFont(gameFont);
        if (ImGui.InputTextMultiline("###Note" + key, ref note, 2048, new(-1, 90)))
        {
            if (note.Length == 0) C.Notes.Remove(key);
            else C.Notes[key] = note;
            storage.Changed();
        }
        ImGui.PopFont();
    }

    private string search = "", previous = "";
    private int searchLang = -1;
    private readonly List<(string Name, string Advice)> matches = new();
    private void Bestiary()
    {
        Label(T("Lookup"), Muted, wrap:true);
        ImGui.PushFont(gameFont);
        ImGui.SetNextItemWidth(Math.Min(380, ImGui.GetContentRegionAvail().X * .75f));
        ImGui.InputText("###filter", ref search, 128);
        ImGui.PopFont();
        ImGui.SameLine();
        if (ImGui.Button("×###resetSearch")) search = "";
        if (searchLang != L || previous != search)
        {
            var term = search.Trim();
            matches.Clear();
            foreach (var (id,name) in live.Enemies())
            {
                var hint = Guide.Enemy(id,L);
                if ((name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                     hint.Contains(term, StringComparison.OrdinalIgnoreCase)) && !matches.Contains((name,hint)))
                    matches.Add((name,hint));
            }
            previous = search;
            searchLang = L;
        }
        ImGui.SameLine(); Label($"{matches.Count}", Gold);
        if (!ImGui.BeginTable("enemyList", 2, ImGuiTableFlags.ScrollY | ImGuiTableFlags.RowBg |
            ImGuiTableFlags.BordersInnerV, new(0, -1))) return;
        try
        {
            ImGui.TableSetupScrollFreeze(0,1);
            ImGui.TableSetupColumn(T("Enemy"), ImGuiTableColumnFlags.WidthStretch, 1);
            ImGui.TableSetupColumn(T("Tactic"), ImGuiTableColumnFlags.WidthStretch, 2.1f);
            ImGui.TableHeadersRow();
            foreach (var pair in matches)
            {
                ImGui.TableNextColumn(); Label(pair.Name, Gold, true, true);
                ImGui.TableNextColumn(); Label(pair.Advice, wrap:true);
            }
        }
        finally { ImGui.EndTable(); }
    }

    private void Items()
    {
        Choose();
        bool current = Ready && dungeon == live.Dungeon;
        if (current)
        {
            ImGui.SameLine();
            ImGui.Checkbox($"{T("Held")}###held", ref held);
        }
        Label(T("ItemTip"), Muted, wrap:true);
        var list = current ? live.Items : live.Catalog(dungeon);
        if (!ImGui.BeginTable("items", current ? 3 : 2, ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerV)) return;
        try
        {
            ImGui.TableSetupColumn(T("Stock"), ImGuiTableColumnFlags.WidthStretch, 1);
            if (current) ImGui.TableSetupColumn(T("Held"), ImGuiTableColumnFlags.WidthFixed, 154);
            ImGui.TableSetupColumn(T("Effect"), ImGuiTableColumnFlags.WidthStretch, 1.65f);
            ImGui.TableHeadersRow();
            for (int i = 0; i < list.Count; ++i)
            {
                var item = list[i];
                if (current && held && item.Count == 0 && !item.Active) continue;
                ImGui.TableNextColumn();
                Label(item.Name, item.Stone ? Blue : item.Active ? Mint : null, true, true);
                if (ImGui.IsItemHovered()) { ImGui.BeginTooltip(); ImGui.PushTextWrapPos(390); Label(item.Description, game:true); ImGui.PopTextWrapPos(); ImGui.EndTooltip(); }
                if (current)
                {
                    ImGui.TableNextColumn();
                    string status = item.Stone ? "Held" : item.Active ? "Active" : item.Count == 0 ? "" :
                        item.Count >= 3 ? "Full" : item.Usable ? "Ready" : "Blocked";
                    Label($"{item.Count}   {(status == "" ? "" : T(status))}",
                        item.Active ? Mint : item.Count >= 3 ? Gold : item.Usable ? Blue : Muted, wrap:true);
                }
                ImGui.TableNextColumn();
                Label(item.Description, Muted, true, true);
            }
        }
        finally { ImGui.EndTable(); }
    }

    private void History()
    {
        int pages = Math.Max(1, (storage.Count + Storage.PageSize - 1) / Storage.PageSize);
        page = Math.Clamp(page, 0, pages - 1);
        var rows = storage.Page(page);
        if (rows.Count == 0 && pages == 1) { Label(T("Empty"), Muted, wrap:true); return; }
        if (ImGui.ArrowButton("###prev", ImGuiDir.Left)) page = Math.Max(0, page - 1);
        ImGui.SameLine(); Label($"{page+1} / {pages}");
        ImGui.SameLine();
        if (ImGui.ArrowButton("###next", ImGuiDir.Right)) page = Math.Min(pages - 1, page + 1);
        if (ImGui.BeginTable("runs", 6, ImGuiTableFlags.RowBg | ImGuiTableFlags.Resizable))
        {
            ImGui.TableSetupColumn(T("Started"), ImGuiTableColumnFlags.WidthStretch, 1.6f);
            ImGui.TableSetupColumn("DD", ImGuiTableColumnFlags.WidthStretch, 2.15f);
            ImGui.TableSetupColumn(T("Section"));
            ImGui.TableSetupColumn(T("Elapsed"));
            ImGui.TableSetupColumn(T("Deaths"));
            ImGui.TableSetupColumn(T("Result"));
            ImGui.TableHeadersRow();
            foreach (var r in rows)
            {
                ImGui.TableNextColumn();
                if (ImGui.Selectable($"{r.Started.LocalDateTime:yyyy/MM/dd HH:mm}###{r.Id:N}",
                    selected?.Id == r.Id, ImGuiSelectableFlags.SpanAllColumns)) selected = r;
                ImGui.TableNextColumn(); Label(live.DungeonName(r.Dungeon), game:true, wrap:true);
                ImGui.TableNextColumn(); Label($"{r.First}–{r.Last}");
                ImGui.TableNextColumn(); Label(Time(r.Seconds));
                ImGui.TableNextColumn(); Label(r.Deaths.ToString());
                ImGui.TableNextColumn(); Label(T(r.Cleared ? "Clear" : "Ended"), r.Cleared ? Mint : Muted, wrap:true);
            }
            ImGui.EndTable();
        }
        Label(T("Select"), Muted, wrap:true);
        if (selected is not { } run) return;
        if (Button("Compare")) reference = run;
        if (reference != null)
        {
            ImGui.SameLine(); if (Button("Unpin")) reference = null;
        }
        if (reference is { } other)
            Label($"{T("Reference")}   {other.Started.LocalDateTime:yyyy/MM/dd HH:mm}   {other.First}–{other.Last}");
        Section($"{run.Started.LocalDateTime:yyyy/MM/dd HH:mm}    /    {Time(run.Seconds)}");
        if (ImGui.BeginTable("splits", 5, ImGuiTableFlags.RowBg))
        {
            for (int i = 0; i < run.Splits.Length; ++i)
            {
                ImGui.TableNextColumn();
                Label($"{run.First+i}F   {Time(run.Splits[i])}", Blue);
                if (reference is { } b && b.Dungeon == run.Dungeon && b.First == run.First && i < b.Splits.Length)
                {
                    var diff = run.Splits[i] - b.Splits[i];
                    Label((diff > 0 ? "+" : diff == 0 ? "=" : "−") + Time(Math.Abs(diff)), diff > 0 ? Red : Mint);
                }
            }
            ImGui.EndTable();
        }
    }

    private void Toggle(string key, bool value, Action<bool> set)
    {
        if (ImGui.Checkbox($"{T(key)}###{key}", ref value)) { set(value); storage.Changed(); }
    }
    private void Slider(string key, int value, int min, int max, Action<int> set)
    {
        ImGui.SetNextItemWidth(Math.Min(270, ImGui.GetContentRegionAvail().X * .42f));
        if (ImGui.SliderInt($"{T(key)}###{key}", ref value, min, max))
        { set(Math.Clamp(value, min, max)); storage.Changed(); }
    }
    private void Settings()
    {
        SettingsRequested = false;
        if (storage.Error != null) { if (Button("Retry")) { storage.Retry(); languageChanged(); } }
        Toggle("Auto", C.AutoHud, v => C.AutoHud = v);
        Toggle("Lock", C.LockHud, v => C.LockHud = v);
        ImGui.SameLine();
        if (Button("Reset")) recenter = true;
        Label(T("HudHelp"), Muted, wrap:true);
        Section(T("Bestiary"));
        Toggle("ThreatMarkers", C.ThreatMarkers, v => C.ThreatMarkers = v);
        Toggle("ThreatOverlay", C.ThreatOverlay, v => C.ThreatOverlay = v);
        if (C.ThreatOverlay)
        {
            Slider("ThreatLimit", C.ThreatLimit, 1, 6, v => C.ThreatLimit = v);
            Slider("ThreatX", C.ThreatX, 0, 100, v => C.ThreatX = v);
            Slider("ThreatY", C.ThreatY, 0, 100, v => C.ThreatY = v);
            if (!Ready) ImGui.Checkbox($"{T("PreviewThreats")}###PreviewThreats", ref showSample);
            previewThreats = showSample;
        }
        Label(T("ThreatHelp"), Muted, wrap:true);
        Section(T("Explore"));
        Toggle("Radar", C.Radar, v => C.Radar = v);
        Toggle("Map", C.ShowMap, v => C.ShowMap = v);
        Toggle("Trail", C.ShowTrail, v => C.ShowTrail = v);
        Toggle("ShowEnemies", C.ShowEnemies, v => C.ShowEnemies = v);
        Toggle("ShowChests", C.ShowChests, v => C.ShowChests = v);
        Toggle("Casts", C.ShowCasts, v => C.ShowCasts = v);
        Toggle("Tips", C.ShowTips, v => C.ShowTips = v);
        Toggle("Alerts", C.Alerts, v => C.Alerts = v);
        ImGui.Spacing();
        Slider("Range", C.Range, 15, 100, v => C.Range = v);
        Slider("Size", (int)MathF.Round(C.Scale * 100), 70, 160, v => C.Scale = v * .01f);
        Slider("Hp", C.DangerHp, 0, 90, v => C.DangerHp = v);
        Slider("Warn", C.WarnMinutes, 0, 45, v => C.WarnMinutes = v);
        Slider("Reserve", C.Reserve, 0, 25, v => C.Reserve = v);
    }

    private void Commands() => commandsTab.Draw(C.Language);

    private void Language()
    {
        string? next = StandardPluginTabs.DrawLanguageSelector(T("Language"), T("LanguageHelp"), C.Language);
        if (next == null || next == C.Language) return;
        C.Language = next;
        storage.Changed();
        languageChanged();
    }
    private void Support() => StandardPluginTabs.DrawSupportContent(T("Thanks"), T("Free"), T("Recipient"), T("Donate"));
}
