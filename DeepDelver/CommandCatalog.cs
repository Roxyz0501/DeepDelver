using Roxyz0501.Dalamud.CommonUi;

namespace DeepDelver;

internal static class CommandCatalog
{
    internal const string Root = "/ddv", Config = "config", Hud = "hud", Mark = "mark", Undo = "undo";

    internal static readonly PluginCommand[] Rows =
    [
        new(Root, new InfoText(
            "Open or close the guide panel.", "攻略パネルを開閉します。",
            "Öffnet oder schließt das Übersichtsfenster.", "Ouvre ou ferme le panneau du guide.",
            "공략 창을 열거나 닫습니다.", "打开或关闭攻略面板。", "開啟或關閉攻略面板。")),
        new(Root, new InfoText(
            "Open the Settings tab.", "「設定」タブを開きます。",
            "Öffnet den Reiter „Einstellungen“.", "Ouvre l’onglet « Réglages ».",
            "설정 탭을 엽니다.", "打开设置选项卡。", "開啟設定分頁。"), [Config]),
        new(Root, new InfoText(
            "Show or hide the HUD in Deep Dungeons.", "ディープダンジョン内のHUDの表示を切り替えます。",
            "Blendet das HUD im Tiefen Gewölbe ein oder aus.", "Affiche ou masque le HUD en donjon sans fond.",
            "딥 던전에서 HUD를 표시하거나 숨깁니다.", "显示或隐藏深层迷宫内的 HUD。", "顯示或隱藏深層迷宮內的 HUD。"), [Hud]),
        new(Root, new InfoText(
            "Mark your position as a hazard on this floor only.", "現在地に、この階だけの注意印を置きます。",
            "Markiert deinen Standort nur auf dieser Ebene als Gefahr.", "Signale un danger à votre position pour cet étage uniquement.",
            "현재 위치에 이 층에서만 보이는 주의 표시를 남깁니다.", "在当前位置放置仅本层可见的警示标记。", "在目前位置放置僅本層可見的警示標記。"), [Mark]),
        new(Root, new InfoText(
            "Remove your last hazard mark on this floor.", "この階で最後に置いた注意印を消します。",
            "Entfernt deine letzte Warnmarkierung auf dieser Ebene.", "Retire votre dernière marque de danger à cet étage.",
            "이 층에서 마지막으로 남긴 주의 표시를 지웁니다.", "移除本层最后放置的警示标记。", "移除本層最後放置的警示標記。"), [Undo])
    ];
}
