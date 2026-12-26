using System.Numerics;
using Dalamud.Bindings.ImGui;
using static DeepDelver.Route;

namespace DeepDelver;

internal sealed partial class Panel
{
    private static readonly Vector4 Violet = new(.85f, .62f, 1, 1);
    private static readonly Vector4 Slate = new(.15f, .25f, .32f, 1);
    private static readonly Vector4 Deep = new(.025f, .052f, .077f, 1);
    private static Vector4 Tint(Kind kind) => kind switch
    {
        Kind.Enemy => Red, Kind.Exit => Mint, Kind.Return => Violet,
        Kind.Ally => Blue, Kind.Marker => new(1,.36f,.7f,1), _ => Gold
    };
    private string Legend(Kind kind) => T(kind switch
    {
        Kind.Exit => "Pass", Kind.Return => "Revive", Kind.Marker => "Mark", _ => kind.ToString()
    });

    private void Radar(float size)
    {
        var draw = ImGui.GetWindowDrawList();
        var pos = ImGui.GetCursorScreenPos();
        ImGui.Dummy(new(size));
        var center = pos + new Vector2(size / 2);
        float radius = size / 2 - 9, scale = (radius - 8) / C.Range;
        draw.AddCircleFilled(center, radius, Color(Deep), 64);
        draw.AddCircle(center, radius, Color(Slate), 64, 1.5f);
        draw.AddCircle(center, radius * .5f, Color(Slate), 48);
        draw.AddLine(center - new Vector2(radius,0), center + new Vector2(radius,0), Color(Slate));
        draw.AddLine(center - new Vector2(0,radius), center + new Vector2(0,radius), Color(Slate));
        draw.AddText(new(center.X-5, pos.Y-2), Color(Mint), "N");
        draw.AddText(new(pos.X, pos.Y+size-18), Color(Muted), $"{C.Range}y");
        if (C.ShowTrail)
        {
            for (int i = 1; i < Survey.Trail.Count; i++)
            {
                var a = (Survey.Trail[i-1] - Survey.Origin) * scale;
                var b = (Survey.Trail[i] - Survey.Origin) * scale;
                if (a.LengthSquared() <= radius*radius && b.LengthSquared() <= radius*radius)
                    draw.AddLine(center+a, center+b, Color(Blue with { W = .65f }), 2);
            }
        }
        for (int i = Survey.Contacts.Count - 1; i >= 0; --i)
        {
            var c = Survey.Contacts[i];
            var p = center + (c.Position - Survey.Origin) * scale;
            var color = Color(Tint(c.Kind));
            if (c.Distance > C.Range) continue;
            switch (c.Kind)
            {
                case Kind.Enemy:
                    draw.AddLine(p, p + new Vector2(MathF.Sin(c.Rotation), MathF.Cos(c.Rotation)) * 10, color, 2);
                    int number = WarningNumber(c);
                    if (number > 0)
                    {
                        float r = number < 10 ? 7.5f : 9f;
                        draw.AddCircleFilled(p,r+1,Color(Deep),20);
                        draw.AddCircleFilled(p,r,Color(AlertColor(c)),20);
                        if (c.Targeted) draw.AddCircle(p,r+1.5f,Color(Vector4.One),20,1.5f);
                        var offset = ImGui.CalcTextSize(Numbers[number])*(6.5f/ImGui.GetFontSize());
                        draw.AddText(ImGui.GetFont(),13,p-offset,Color(Deep),Numbers[number]);
                    }
                    else
                    {
                        draw.AddCircleFilled(p, c.Aggro ? 5 : 3.5f, color, 12);
                        if (c.Targeted || c.Aimed) draw.AddCircle(p, 7, Color(c.Aimed ? Gold : Vector4.One), 16, 1.5f);
                    }
                    break;
                case Kind.Chest:
                    draw.AddRectFilled(p - new Vector2(4), p + new Vector2(4), color, 1);
                    break;
                case Kind.Marker:
                    draw.AddLine(p-new Vector2(5), p+new Vector2(5), color, 2);
                    draw.AddLine(p-new Vector2(5,-5), p+new Vector2(5,-5), color, 2);
                    break;
                case Kind.Ally: draw.AddCircleFilled(p, 3.5f, color, 10); break;
                default:
                    draw.AddCircle(p, 6, color, 16, 2.5f);
                    draw.AddCircleFilled(p, 2, color, 8);
                    break;
            }
        }
        var dir = new Vector2(MathF.Sin(Survey.Facing), MathF.Cos(Survey.Facing));
        var right = new Vector2(-dir.Y, dir.X);
        draw.AddTriangleFilled(center + dir*9, center - dir*5 + right*5, center - dir*5 - right*5, Color(Vector4.One));
    }

    private void Map(float size)
    {
        var draw = ImGui.GetWindowDrawList();
        var pos = ImGui.GetCursorScreenPos();
        ImGui.Dummy(new(size));
        float step = size / 5f;
        draw.AddRectFilled(pos, pos + new Vector2(size), Color(Deep), 6);
        var rooms = live.Rooms;
        var route = Pathfinder.Route(rooms, live.PlayerRoom);
        for (int i = 0; i < 25; ++i)
        {
            var r = rooms[i];
            var p = pos + new Vector2(i%5+.5f, i/5+.5f) * step;
            if (!r.Revealed) { draw.AddCircleFilled(p, 1.4f, Color(Slate), 8); continue; }
            bool lit = (route & (1u << i)) != 0;
            if (r.East && i%5 < 4 && rooms[i+1].Revealed && rooms[i+1].West)
                draw.AddLine(p, p+new Vector2(step,0), Color(lit && (route & (1u<<(i+1))) != 0 ? Mint : Slate), 3);
            if (r.South && i < 20 && rooms[i+5].Revealed && rooms[i+5].North)
                draw.AddLine(p, p+new Vector2(0,step), Color(lit && (route & (1u<<(i+5))) != 0 ? Mint : Slate), 3);
            var h = new Vector2(step*.33f);
            draw.AddRectFilled(p-h, p+h, Color(lit ? new(.07f,.38f,.35f,1) : Slate), 3);
            if (r.Return || r.Passage || r.Home)
                draw.AddRect(p-h, p+h, Color(r.Return ? Violet : r.Passage ? Mint : Blue), 3, ImDrawFlags.None, 2);
            if (i == live.PlayerRoom) draw.AddCircleFilled(p, step*.15f, Color(Vector4.One), 12);
            else if (r.Passage || r.Return)
                draw.AddCircle(p, step*.14f, Color(r.Passage ? Mint : Violet), 12, 2);
        }
    }

    private void Progress(bool small)
    {
        int floor = live.Floor;
        int pace = PerFloor(live.Dungeon, floor, live.Seconds, C.Reserve);
        bool late = C.Alerts && live.Seconds >= 0 && (live.Seconds <= C.WarnMinutes * 60 || pace == 0);
        Label($"{floor}F   /   {End(floor)}F", Mint);
        ImGui.SameLine(); Label($"{T("Remaining")}  {Time(live.Seconds)}", late ? Red : Vector4.One);
        if (!small) { ImGui.SameLine(); Label($"{T("Here")}  {Time(Trip.Here)}", Blue); }
        if (pace >= 0)
        {
            if (!small) ImGui.SameLine();
            Label($"{T("Pace")}  {Time(pace)}", pace == 0 ? Red : Gold);
        }
        if (small)
        {
            if (pace >= 0 && ImGui.GetContentRegionAvail().X > 285) ImGui.SameLine();
            Label($"{T("Here")}  {Time(Trip.Here)}", Blue);
        }
        var pos = ImGui.GetCursorScreenPos();
        float width = ImGui.GetContentRegionAvail().X;
        var draw = ImGui.GetWindowDrawList();
        int index = (floor-1)%10;
        for (int i = 0; i < 10; ++i)
            draw.AddRectFilled(pos + new Vector2(i*width/10,0), pos + new Vector2((i+1)*width/10-3,5),
                Color(i == index ? Gold : i < index ? Mint : Slate), 2);
        ImGui.Dummy(new(width, 5));
        if (late) Label(T("Late"), Red);
    }

    private void Warnings()
    {
        bool low = C.Alerts && Survey.Hp > 0 && Survey.Hp <= C.DangerHp;
        bool crowd = C.Alerts && Survey.Threats > 1;
        if (low) Label($"{T("Low")}   {Survey.Hp}%", Red);
        if (crowd) Label($"{T("Aggro")}   ×{Survey.Threats}", Red);
        if (C.ShowEnemies && Survey.BossPair(live.Dungeon, live.Floor, out var grief, out var eater))
        {
            int gap = Math.Abs(grief.Hp - eater.Hp);
            var accent = gap >= 25 ? Red : gap >= 20 ? Gold : Mint;
            Label($"{grief.Name}   {grief.Hp}%", grief.Hp > eater.Hp ? accent : Muted, true, true);
            Label($"{eater.Name}   {eater.Hp}%", eater.Hp > grief.Hp ? accent : Muted, true, true);
            Label($"{T("Gap")}   {gap} / 25", accent);
        }
        if (C.ShowCasts && Survey.Cast is { } cast)
        {
            Label($"{cast.Name}   /   {cast.Cast}   {cast.Seconds:0.0}s", Gold, true, true);
            if (cast.Aimed || cast.Interrupt)
                Label((cast.Aimed ? T("You") + "  " : "") + (cast.Interrupt ? T("Interrupt") : ""), cast.Aimed ? Red : Mint);
        }
        if (low || crowd)
        {
            int options = 0;
            for (int i = 0; i < live.Items.Count && options < 2; ++i)
            {
                var it = live.Items[i];
                if (it.Stone || !it.Usable || it.Count == 0 || it.Active ||
                    it.Id is not (4 or 10 or 17 or 19 or 20 or 26 or 32)) continue;
                if (++options == 1) Label(T("Use"), Gold);
                Label($"{it.Name}   ×{it.Count}", game:true, wrap:true);
            }
        }
    }

    private int WarningNumber(Contact c) =>
        C.AutoHud && C.ThreatMarkers && !Trip.Completed && c.Slot >= 0 ? Survey.Dangers.NumberOf(c.ObjectId) : 0;

    private void EnemyTip()
    {
        var focus = Survey.Focus;
        if (focus == null || Guide.Enemy(focus.Value.NameId, L).Length == 0)
            foreach (var c in Survey.Contacts)
                if (c.Kind == Kind.Enemy && Guide.Enemy(c.NameId,L).Length > 0) { focus = c; break; }
        if (focus is { } enemy && Guide.Enemy(enemy.NameId, L) is { Length: > 0 } hint)
        {
            Label($"{enemy.Name}  {enemy.Distance:0}y   {enemy.Hp}%", Gold, true, true);
            Label(hint, wrap:true);
        }
    }

    private void Tactics()
    {
        if (!C.ShowTips) return;
        if (!C.ThreatOverlay) EnemyTip();
        if (Boss(live.Dungeon, live.Floor) is var boss && boss > 0 && live.Floor >= boss-1 && live.Floor <= boss)
        {
            Label($"{T("Boss")}  {boss}F", Gold);
            Label(Guide.Tip(live.Dungeon, End(live.Floor), L), wrap:true);
        }
        if (C.Notes.TryGetValue(Key(live.Dungeon, live.Floor), out var note))
        {
            var first = note.IndexOf('\n');
            int cut = Math.Min(first < 0 ? note.Length : first, 76);
            if (cut > 0 && char.IsHighSurrogate(note[cut-1])) --cut;
            Label(note[..cut], Mint, true, true);
        }
    }

    private void Hud()
    {
        var viewport = ImGui.GetMainViewport();
        float radar = Math.Clamp(C.Scale,.7f,1.6f)*158;
        float width = Math.Max(350, radar*2+42);
        var cond = recenter ? ImGuiCond.Always : ImGuiCond.FirstUseEver;
        ImGui.SetNextWindowPos(viewport.WorkPos + (recenter ? viewport.WorkSize*.5f : new Vector2(24, 28)),
            cond, recenter ? new Vector2(.5f) : Vector2.Zero);
        recenter = false;
        ImGui.SetNextWindowSizeConstraints(new(width, 0), new(width, Math.Max(160, viewport.WorkSize.Y-50)));
        ImGui.SetNextWindowBgAlpha(.91f);
        var flags = ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoFocusOnAppearing |
            ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoCollapse;
        if (C.LockHud) flags |= ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoTitleBar;
        var show = ImGui.Begin("Deep Delver   /ddv###DeepDelverHUD", flags);
        try
        {
            if (!show) return;
            Progress(true);
            Warnings();
            if (C.Radar || C.ShowMap)
            {
                if (C.Radar) Radar(radar);
                if (C.ShowMap)
                {
                    if (C.Radar) ImGui.SameLine();
                    Map(radar);
                }
            }
            Label($"{T("Pass")}  {live.PassageProgress}    /    {T("Revive")}  {live.ReturnProgress}", Mint, wrap:true);
            if (C.ShowChests)
            {
                int full = 0;
                for (int i = 0; i < live.Items.Count; i++)
                    if (!live.Items[i].Stone && live.Items[i].Count >= 3) full++;
                Label($"{T("Chest")}  {Survey.Chests}     {T("Hoard")}  {live.Hoards}     {T("Full")}  {full}", Gold, wrap:true);
            }
            if (C.ShowTips && live.Items.Count > 14 && live.Items[14] is { Id: 15 or 35 } raise)
            {
                Label($"{raise.Name}  ×{raise.Count}", raise.Active ? Mint : Muted, true, true);
                if (raise.Active) { ImGui.SameLine(); Label(T("Active"), Mint); }
            }
            for (int i = 0; i < live.Effects.Count; i++)
            {
                var effect = live.Effects[i];
                if (effect.Next) { Label(T("Next"), Blue); ImGui.SameLine(); }
                Label(effect.Name, effect.Next ? Blue : Muted, true, true);
            }
            Tactics();
        }
        finally { ImGui.End(); }
    }

    private void Explore()
    {
        if (!Ready)
        {
            if (Trip.Active) Label(T("Wait"), Muted);
            else Prepare();
            return;
        }
        Label(live.Name, Mint, true);
        ImGui.SameLine(); Label($"{T("Gear")}   +{live.Weapon} / +{live.Armor}     {T("Hoard")}  {live.Hoards}");
        Progress(false);
        Warnings();
        if (ImGui.BeginTable("field", 2, ImGuiTableFlags.BordersInnerV))
        {
            try
            {
                ImGui.TableNextColumn();
                Section($"{T("Radar")}    /    {T("Map")}");
                float size = Math.Min(214, (ImGui.GetContentRegionAvail().X-10)/2);
                Radar(size); ImGui.SameLine(); Map(size);
                Label($"{T("Pass")}  {live.PassageProgress}", Mint); ImGui.SameLine();
                Label($"{T("Revive")}  {live.ReturnProgress}", Violet);
                Label(T("Steps"), Muted, wrap:true);
                if (Button("Pin")) Survey.Mark();
                ImGui.SameLine(); if (Button("Undo")) Survey.Undo();
                Label($"{T("Marked")}   {Survey.Marks.Count}", Tint(Kind.Marker));
                Label(T("Scope"), Muted, wrap:true);
                ImGui.TableNextColumn();
                Section($"{T("Near")}   /   {C.Range}y");
                int shown = 0;
                foreach (var c in Survey.Contacts)
                {
                    int number = WarningNumber(c);
                    if (number > 0) Label($"{c.Distance,3:0}y  #{number}", AlertColor(c));
                    else Label($"{c.Distance,3:0}y  {Legend(c.Kind)}", Tint(c.Kind));
                    if (c.Kind == Kind.Enemy)
                    {
                        ImGui.SameLine();
                        Label($"{(c.Targeted ? "> " : "")}{c.Name}  {c.Hp}%  {c.Cast}", c.Aggro ? Red : null, true, true);
                        if (ImGui.IsItemHovered() && Guide.Enemy(c.NameId,L) is { Length: >0 } hint)
                        { ImGui.BeginTooltip(); ImGui.PushTextWrapPos(350); Label(hint); ImGui.PopTextWrapPos(); ImGui.EndTooltip(); }
                    }
                    if (++shown == 10) break;
                }
                if (shown == 0) Label("–", Muted);
                if (live.Effects.Count > 0) Section(T("Effects"));
                for (int i = 0; i < live.Effects.Count; i++)
                {
                    var e = live.Effects[i];
                    if (e.Next) { Label(T("Next"),Blue); ImGui.SameLine(); }
                    Label(e.Name, e.Next ? Blue : Violet, true, true);
                    if (ImGui.IsItemHovered()) { ImGui.BeginTooltip(); ImGui.PushTextWrapPos(350); Label(e.Description, game:true); ImGui.PopTextWrapPos(); ImGui.EndTooltip(); }
                }
            }
            finally { ImGui.EndTable(); }
        }
        Advice(live.Dungeon, End(live.Floor));
    }
}
