using Dalamud;
using Dalamud.Interface.ManagedFontAtlas;
using Roxyz0501.Dalamud.CommonUi;

namespace DeepDelver;

internal static class Loc
{
    public static readonly Dictionary<string, string[]> Messages = Read();
    private static Dictionary<string,string[]> Read()
    {
        using var stream = typeof(Loc).Assembly.GetManifestResourceStream("DeepDelver.Text.tsv")!;
        using var reader = new StreamReader(stream);
        var rows = new Dictionary<string,string[]>();
        while (reader.ReadLine() is {} s)
        {
            string[] parts = s.Split('\t');
            rows.Add(parts[0], parts[1..]);
        }
        return rows;
    }

    public static string Get(int lang, string key)
    {
        if (!Messages.TryGetValue(key, out var row)) return key;
        if ((uint)lang < row.Length && row[lang].Length != 0) return row[lang];
        return row.Length > 1 && row[1].Length != 0 ? row[1] : key;
    }

    public static string FontText()
    {
        var text = new System.Text.StringBuilder("× × − · • – / + %");
        foreach (var row in Messages.Values) foreach (var value in row) text.Append(value);
        var commands = new StandardPluginCommands(CommandCatalog.Rows);
        foreach (var (code, name) in StandardPluginTabs.Languages)
            text.Append(name).Append(commands.GetFontText(code));
        for (int d = 1; d <= 4; ++d)
            for (int f = 10; f <= Route.Last(d); f += 10)
                for (int l = 0; l < 7; ++l) text.Append(Guide.Tip(d, f, l));
        return text.Append(Guide.EnemyText).ToString();
    }
}

internal sealed class Fonts : IDisposable
{
    private readonly IFontHandle[] faces;
    internal Fonts(IFontAtlas atlas, string extra = "")
    {
        var ranges = (Loc.FontText() + extra +
            new string(Enumerable.Range(32, 95).Select(i => (char)i).ToArray())).ToGlyphRange();
        faces = Enumerable.Range(0, 4).Select(face => atlas.NewDelegateFontHandle(step =>
            step.OnPreBuild(toolkit => toolkit.AddDalamudAssetFont(DalamudAsset.NotoSansCjkRegular,
                new SafeFontConfig { SizePx = 17, FontNo = face, GlyphRanges = ranges })))).ToArray();
    }
    internal IDisposable Push(int lang) => faces[lang switch { 4 => 1, 5 => 2, 6 => 3, _ => 0 }].Push();
    public void Dispose() { foreach (var face in faces) face.Dispose(); }
}
