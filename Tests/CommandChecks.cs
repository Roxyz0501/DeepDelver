using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using DeepDelver;
using Roxyz0501.Dalamud.CommonUi;

internal static unsafe class CommandChecks
{
    private static readonly string[] Inputs = ["/ddv", "/ddv config", "/ddv hud", "/ddv mark", "/ddv undo"];
    private static readonly string[] Subheadings = ["サブコマンド", "Subcommand", "Unterbefehl", "Sous-commande", "하위 명령어", "子命令", "子指令"];
    private static int writes;
    private static string? copied;

    // Route both ImGui logging and copy clicks to this test context only.
    internal static void Bind()
    {
        var io = ImGui.GetIO();
        io.SetClipboardTextFn = (delegate* unmanaged[Cdecl]<void*, byte*, void>)&Capture;
        io.GetClipboardTextFn = null;
        io.ClipboardUserData = null;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvCdecl)])]
    private static void Capture(void* data, byte* text)
    {
        copied = Marshal.PtrToStringUTF8((nint)text);
        writes++;
    }

    internal static void Definitions(Action<bool, string> check)
    {
        check(CommandCatalog.Rows.Length == Inputs.Length, "five public inputs");
        for (int i = 0; i < Inputs.Length; ++i)
        {
            var row = CommandCatalog.Rows[i];
            check(row.Cells.SequenceEqual(Inputs[i].Split(' ')) && row.ClipboardText == Inputs[i], Inputs[i]);
            var texts = StandardPluginTabs.Languages.Select(l => row.Description.Get(l.Code)).ToArray();
            check(texts.Distinct().Count() == 7 && !texts.Any(string.IsNullOrWhiteSpace), "translated " + Inputs[i]);
        }
        var example = new PluginCommand("/example", CommandCatalog.Rows[0].Description, ["one", "two"], "\"a b\"");
        check(example.Cells.Length == 3 && example.ClipboardText == "/example one two \"a b\"", "nested syntax");
    }

    internal static void Verify(int lang, Action<Vector2> click, Action logFrame, Action<bool,string> check)
    {
        var code = StandardPluginTabs.Languages[lang].Code;
        var ctx = ImGui.GetCurrentContext();
        var bar = ctx.TabBars.Buf[0];
        string? Title(int i) => Marshal.PtrToStringUTF8((nint)(bar.TabsNames.Buf.Data + bar.Tabs[i].NameOffset));
        check(Title(5) == Loc.Get(lang, "Settings") + "###Settings" &&
              Title(6) == StandardPluginCommands.Title(code) + "###PluginCommandReference" &&
              Title(7) == Loc.Get(lang, "Language") + "###LanguageSettings" &&
              Title(8) == Loc.Get(lang, "Support") + "###Support", "trailing tabs " + code);

        copied = null;
        logFrame();
        foreach (var row in CommandCatalog.Rows)
            check(copied?.Contains(row.Description.Get(code), StringComparison.Ordinal) == true, "rendered " + code + " " + row.ClipboardText);
        for (int i = 0; i < ctx.Tables.Buf.Size; ++i)
        {
            var table = ctx.Tables.Buf[i];
            if (table.LastFrameActive != ctx.FrameCount || table.ColumnsCount != 4 || table.CurrentRow != Inputs.Length) continue;
            var column = table.Columns.Data[1];
            var name = Marshal.PtrToStringUTF8((nint)(table.ColumnsNames.Buf.Data + column.NameOffset));
            check(name == Subheadings[lang] + " 1", "one level " + code);
            var x = table.Columns.Data[3].WorkMinX + 8;
            float height = table.RowPosY2 - table.RowPosY1;
            for (int row = 0; row < Inputs.Length; ++row)
            {
                var before = writes;
                var y = table.RowPosY1 + (row + 1 - Inputs.Length) * height + 8;
                click(new(x,y));
                check(writes == before + 1 && copied == Inputs[row], "copy " + code + " " + Inputs[row]);
            }
            return;
        }
        throw new InvalidOperationException("Missing command table " + code);
    }

    internal static void CheckLayouts(Fonts fonts, Action<bool,string> check)
    {
        var description = CommandCatalog.Rows[0].Description;
        var ctx = ImGui.GetCurrentContext();
        void Render(StandardPluginCommands commands, int expected, string text)
        {
            copied = null;
            ImGui.NewFrame();
            using (fonts.Push(1))
            {
                ImGui.SetNextWindowSize(new(880, 270));
                ImGui.Begin("###CommandTest");
                ImGui.LogToClipboard();
                commands.Draw("en");
                ImGui.LogFinish();
                ImGui.End();
            }
            ImGui.Render();
            int columns = 0;
            for (int i = 0; i < ctx.Tables.Buf.Size; ++i)
                if (ctx.Tables.Buf[i].LastFrameActive == ctx.FrameCount) columns = ctx.Tables.Buf[i].ColumnsCount;
            check(columns == expected && copied?.Contains(text, StringComparison.Ordinal) == true, $"layout {expected}");
        }
        Render(new(), 0, "This plugin has no commands.");
        Render(new(CommandCatalog.Rows[0]), 3, "/ddv");
        Render(new(new PluginCommand("/example", description, ["one", "two"])), 5, "Subcommand 2");
    }

    internal static void SelectLanguage(int index, Action<Vector2> click)
    {
        click(new(475,110));
        var ctx = ImGui.GetCurrentContext();
        if (ctx.OpenPopupStack.Size != 1) throw new InvalidOperationException("Missing language selector");
        var popup = ctx.OpenPopupStack[0].Window;
        var top = popup->DC.CursorStartPos;
        float step = (popup->DC.CursorPos.Y - top.Y) / StandardPluginTabs.Languages.Count;
        click(top + new Vector2(34, step * index + 8));
    }
}
