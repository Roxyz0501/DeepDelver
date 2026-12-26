using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace DeepDelver;

internal sealed partial class Panel
{
    private bool showSample, previewThreats;
    private Threat? sample;
    private static readonly string[] Numbers = Enumerable.Range(0, ThreatList.Capacity+1)
        .Select(i => i.ToString()).ToArray();
    private static Vector4 AlertColor(Contact c) => c.Aimed || c.Aggro ? Red : Gold;

    // WorldToScreen already returns desktop coordinates. Fan out crowded badges and keep
    // their leaders attached to the projected point, never to a clamped off-screen target.
    internal static bool Place(Vector2 anchor, Vector2 origin, Vector2 extent, float radius,
        ReadOnlySpan<Vector2> placed, out Vector2 center)
    {
        center = default;
        var edge = origin + extent;
        if (!float.IsFinite(anchor.X) || !float.IsFinite(anchor.Y) || anchor.X < origin.X ||
            anchor.Y < origin.Y || anchor.X >= edge.X || anchor.Y >= edge.Y) return false;
        float step = radius*2+6;
        var margin = new Vector2(radius+4);
        if (extent.X <= 2*margin.X || extent.Y <= 2*margin.Y) return false;
        for (int i = 0; i < 15; i++)
        {
            int column = i % 5;
            var offset = new Vector2(column switch { 1 => -1, 2 => 1, 3 => -2, 4 => 2, _ => 0 }, -(i/5));
            var p = anchor + offset*step - new Vector2(0,radius+12);
            if (p.Y < origin.Y + margin.Y) p.Y = anchor.Y + radius+12 + (i/5)*step;
            p = Vector2.Clamp(p, origin+margin, edge-margin);
            bool free = true;
            foreach (var other in placed)
                if (Vector2.DistanceSquared(p,other) < step*step - .5f) { free = false; break; }
            if (free) { center = p; return true; }
        }
        return false;
    }

    private static void Badge(ImDrawListPtr draw, Threat t, Vector2 center, float radius)
    {
        uint accent = Color(AlertColor(t.Enemy));
        draw.AddCircleFilled(center, radius+2.5f, Color(Deep), 32);
        draw.AddCircleFilled(center, radius, accent, 32);
        if (t.Enemy.Targeted) draw.AddCircle(center, radius+3, Color(Vector4.One), 32, 1.75f);
        var text = Numbers[t.Number];
        draw.AddText(center - ImGui.CalcTextSize(text)*.5f, Color(Deep), text);
    }

    private void DrawDangers()
    {
        var threats = Survey.Dangers;
        if (threats.Count == 0 || (!C.ThreatMarkers && !C.ThreatOverlay)) return;
        var viewport = ImGui.GetMainViewport();
        var draw = ImGui.GetBackgroundDrawList(viewport);
        var radius = Math.Max(13, ImGui.GetFontSize()*.85f);
        Span<Vector2> placed = stackalloc Vector2[ThreatList.Capacity];
        Span<int> rows = stackalloc int[6];
        int badges = 0, shown = 0, total = 0;
        for (int i = 0; i < threats.Count; ++i)
        {
            var t = threats[i];
            if (!t.Valid || t.Enemy.Distance > C.Range) continue;
            ++total;
            if (shown < C.ThreatLimit) rows[shown++] = i;
            if (!C.ThreatMarkers || !threats.Positioned || project == null || !project(t.Head, out var anchor) ||
                !Place(anchor, viewport.Pos, viewport.Size, radius, placed[..badges], out var center)) continue;
            placed[badges++] = center;
            uint accent = Color(AlertColor(t.Enemy));
            draw.AddLine(center, anchor, Color(Deep), 5);
            draw.AddLine(center, anchor, accent, 2);
            draw.AddCircleFilled(anchor, 3, accent, 10);
            Badge(draw, t, center, radius);
        }
        if (C.ThreatOverlay && shown > 0) DangerWindow(rows[..shown], total);
    }

    private void DrawSampleThreat() => DangerWindow([], 0);

    private void DangerWindow(ReadOnlySpan<int> rows, int total)
    {
        var view = ImGui.GetMainViewport();
        var pivot = new Vector2(C.ThreatX/100f, C.ThreatY/100f);
        var inset = new Vector2(12);
        float width = Math.Min(Math.Max(315, ImGui.GetFontSize()*21), view.WorkSize.X - 24);
        if (width < 100 || view.WorkSize.Y < 120) return;
        ImGui.SetNextWindowPos(view.WorkPos + inset + (view.WorkSize-inset*2)*pivot, ImGuiCond.Always, pivot);
        ImGui.SetNextWindowSizeConstraints(new(width, 0), new(width, view.WorkSize.Y-24));
        ImGui.SetNextWindowBgAlpha(.93f);
        var flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoSavedSettings |
            ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoFocusOnAppearing |
            ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoMove;
        var visible = ImGui.Begin("###DeepDelverWarnings", flags);
        try
        {
            if (!visible) return;
            var pos = ImGui.GetWindowPos();
            var draw = ImGui.GetWindowDrawList();
            draw.AddRectFilled(pos, pos + new Vector2(width, 3), Color(Gold));
            Label(total == 0 ? T("PreviewThreats") : T("Bestiary"), Gold);
            if (total > 0)
            {
                ImGui.SameLine();
                Label(Numbers[rows.Length] + " / " + Numbers[total], Muted);
                for (int i = 0; i < rows.Length; ++i) DangerRow(Survey.Dangers[rows[i]]);
            }
            else
            {
                if (sample == null)
                {
                    var name = live.Enemies().First(x => x.Id == 2566).Name;
                    sample = new(new(Kind.Enemy, default, 9, name, 2566, Aggro:true), 1, name+"    9y");
                }
                DangerRow(sample.Value);
            }
        }
        finally { ImGui.End(); }
    }

    private void DangerRow(Threat t)
    {
        ImGui.Separator();
        float r = Math.Max(11, ImGui.GetFontSize()*.74f);
        var start = ImGui.GetCursorScreenPos();
        var draw = ImGui.GetWindowDrawList();
        Badge(draw, t, start + new Vector2(r+3, r+4), r);
        ImGui.Indent(2*r+17);
        try
        {
            var c = t.Enemy;
            Label(t.Title, AlertColor(c), game:true, wrap:true);
            if (c.Cast.Length != 0)
            {
                Label(c.Cast, Blue, true, true);
                if (c.Interrupt) { ImGui.SameLine(); Label(T("Interrupt"), Mint, wrap:true); }
            }
            Label(Guide.Enemy(c.NameId,L), wrap:true);
        }
        finally { ImGui.Unindent(2*r+17); }
    }
}
