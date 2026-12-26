using Dalamud.Game.Inventory;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace DeepDelver;

internal sealed class Bags
{
    private static readonly GameInventoryType[] Pages = [GameInventoryType.Inventory1, GameInventoryType.Inventory2,
        GameInventoryType.Inventory3, GameInventoryType.Inventory4];
    internal static readonly uint[] Ids = [20309, 23163, 38944, 47102, 4566, 13637, 23167, 38956, 47701];
    internal readonly string[] Names = new string[Ids.Length];
    internal readonly int[] Counts = new int[Ids.Length];
    internal bool? Available;

    public void Refresh(IGameInventory inventory, IDataManager data, bool loggedIn)
    {
        Available = false;
        Array.Clear(Counts);
        if (!loggedIn) return;
        var sheet = data.GetExcelSheet<Item>();
        for (int i = 0; i < Ids.Length; ++i)
            Names[i] ??= sheet.GetRowOrDefault(Ids[i])?.Name.ExtractText() ?? $"#{Ids[i]}";
        foreach (var page in Pages)
        {
            var slots = inventory.GetInventoryItems(page);
            if (slots.Length == 0) return;
            foreach (var slot in slots)
            {
                var i = Array.IndexOf(Ids, slot.ItemId % 1_000_000);
                if (i >= 0) Counts[i] += (int)slot.Quantity;
            }
        }
        Available = true;
    }
}
