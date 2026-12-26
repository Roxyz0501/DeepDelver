using System.Text.RegularExpressions;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Event;
using FFXIVClientStructs.FFXIV.Client.Game.InstanceContent;
using InstanceContentType = FFXIVClientStructs.FFXIV.Client.Game.InstanceContent.InstanceContentType;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using Lumina.Text.ReadOnly;
using RoomFlags = FFXIVClientStructs.FFXIV.Client.Game.InstanceContent.InstanceContentDeepDungeon.RoomFlags;

namespace DeepDelver;

internal readonly record struct LiveItem(int Id, string Name, string Description, int Count = 0,
    bool Usable = false, bool Active = false, bool Stone = false);
internal readonly record struct LiveEffect(string Name, string Description, bool Next = false);
internal readonly record struct LiveRoom(bool Revealed, bool Home, bool Return, bool Passage,
    bool North, bool South, bool West, bool East);

/// <summary>
/// Framework-thread reader. All exposed values are managed copies valid after a successful Read.
/// A failed read during a floor change is not an exit signal. No native pointer survives a call.
/// </summary>
internal sealed class Live(ICondition? condition, ExcelModule excel)
{
    internal Live(ICondition condition, IDataManager data) : this(condition, data.Excel) { }

    private readonly string?[] names = new string?[5];
    private readonly LiveItem[]?[] catalogs = new LiveItem[5][];
    private readonly List<LiveItem> items = new(19);
    private (uint Id, string Name)[]? enemies;

    internal (uint Id, string Name)[] Enemies()
    {
        if (enemies != null) return enemies;
        var sheet = excel.GetSheet<BNpcName>();
        return enemies = Guide.EnemyIds.Order().Select(id =>
            (id, sheet.GetRowOrDefault(id)?.Singular.ExtractText() ?? $"#{id}")).ToArray();
    }
    private readonly List<LiveEffect> effects = new(5);
    private readonly LiveRoom[] rooms = new LiveRoom[25];
    private readonly Dictionary<(EffectKind Kind, byte Id), LiveEffect> effectCache = [];

    internal bool InDungeon => condition?[ConditionFlag.InDeepDungeon] == true;
    internal bool MapReady => InDungeon && !condition![ConditionFlag.BetweenAreas] &&
        !condition[ConditionFlag.BetweenAreas51];
    internal int Dungeon { get; private set; }
    internal int Floor { get; private set; }
    internal int Seconds { get; private set; } = -1;
    internal int Weapon { get; private set; }
    internal int Armor { get; private set; }
    internal int Hoards { get; private set; }
    // These are the two counters as reported by the client, not percentages.
    internal int ReturnProgress { get; private set; }
    internal int PassageProgress { get; private set; }
    internal int PlayerRoom { get; private set; } = -1;
    internal string Name => DungeonName(Dungeon);
    internal IReadOnlyList<LiveItem> Items => items;
    internal IReadOnlyList<LiveEffect> Effects => effects;
    internal IReadOnlyList<LiveRoom> Rooms => rooms;

    internal string DungeonName(int dungeon) => dungeon is < 1 or > 4 ? "" :
        names[dungeon] ??= excel.GetSheet<DeepDungeon>().GetRow((uint)dungeon).Name.ExtractText();

    internal IReadOnlyList<LiveItem> Catalog(int dungeon) => dungeon is < 1 or > 4 ? [] :
        catalogs[dungeon] ??= LoadCatalog(dungeon);

    private LiveItem[] LoadCatalog(int dungeon)
    {
        var row = excel.GetSheet<DeepDungeon>().GetRow((uint)dungeon);
        var result = new List<LiveItem>(20);
        foreach (var slot in row.PomanderSlot)
        {
            var item = slot.Value;
            result.Add(new((int)slot.RowId, item.Name.ExtractText(), Tooltip(item.Tooltip, dungeon)));
        }

        // Secondary items are keyed by their one-based slot in the dungeon's own
        // table. Pilgrim's Traverse mixes two sheets and repeats row 5 across them.
        for (var index = 0; index < row.MagiciteSlot.Count; ++index)
        {
            var rowId = row.MagiciteSlot[index].RowId;
            if (rowId == 0) continue;
            if (dungeon == 2 || (dungeon == 4 && index == 0))
            {
                var item = excel.GetSheet<DeepDungeonMagicStone>().GetRow(rowId);
                result.Add(new(index + 1, item.Name.ExtractText(), item.Tooltip.ExtractText(), Stone: true));
            }
            else
            {
                var item = excel.GetSheet<DeepDungeonDemiclone>().GetRow(rowId);
                result.Add(new(index + 1, item.TitleCase.ExtractText(), item.Description.ExtractText(), Stone: true));
            }
        }
        return result.ToArray();
    }

    // The sheet uses global parameter 109 for the selected floor/area. Resolve it
    // from the requested dungeon even when browsing outside a duty.
    private static string Tooltip(ReadOnlySeString text, int dungeon)
    {
        var macro = text.ToMacroString();
        if (!macro.Contains("gnum109", StringComparison.Ordinal)) return text.ExtractText().Trim();
        return Regex.Replace(macro, @"<(switch\(gnum109|if\(\[gnum109==4\]),([^<>]*)\)>", match =>
        {
            var index = match.Groups[1].Value.StartsWith("switch", StringComparison.Ordinal)
                ? dungeon - 1 : dungeon == 4 ? 0 : 1;
            var choices = match.Groups[2].Value.Split(',');
            return index < choices.Length ? choices[index] : "";
        }, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)).Trim();
    }

    internal unsafe bool Read(uint localEntityId)
    {
        if (!MapReady || localEntityId is 0 or 0xE0000000) return false;
        var framework = EventFramework.Instance();
        if (framework == null) return false;
        var director = framework->GetInstanceContentDeepDungeon();
        if (director == null || director->InstanceContentType != InstanceContentType.DeepDungeon) return false;
        return Copy(ref *director, localEntityId);
    }

    internal bool Copy(ref InstanceContentDeepDungeon state, uint localEntityId)
    {
        var dungeon = state.DeepDungeonId;
        var floor = state.Floor;
        if (dungeon is < 1 or > 4 || floor < 1 || floor > (dungeon == 1 ? 200 : 100)) return false;

        Dungeon = dungeon;
        Floor = floor;
        Seconds = ToSeconds(state.ContentTimeLeft);
        Weapon = state.WeaponLevel;
        Armor = state.ArmorLevel;
        Hoards = state.HoardCount;
        ReturnProgress = state.ReturnProgress;
        PassageProgress = state.PassageProgress;
        CopyInventory(ref state);
        effects.Clear();
        AddEffect(EffectKind.Status, state.DeepDungeonStatusId);
        AddEffect(EffectKind.Ban, state.DeepDungeonBanId);
        AddEffect(EffectKind.Danger, state.DeepDungeonDangerId);
        if (dungeon == 4)
        {
            AddEffect(EffectKind.Gimmick, state.DeepDungeonGimmickEffectIdCurrent);
            AddEffect(EffectKind.Gimmick, state.DeepDungeonGimmickEffectIdNext, true);
        }
        CopyRooms(ref state, localEntityId);
        return true;
    }

    internal static int ToSeconds(float time) => time is > 0 and <= 86400 ? (int)MathF.Ceiling(time) : -1;

    private void CopyInventory(ref InstanceContentDeepDungeon state)
    {
        items.Clear();
        var catalog = Catalog(Dungeon);
        var slots = state.Items;
        for (var i = 0; i < slots.Length; ++i)
        {
            var slot = slots[i];
            var item = catalog[i];
            items.Add(item with { Count = slot.Count, Usable = slot.IsUsable, Active = slot.IsActive });
        }
        foreach (var id in state.Magicite)
        {
            if (id == 0) continue;
            var index = slots.Length + id - 1;
            // Specials have no usage flags in this array. Show them as held only.
            if (index < catalog.Count && catalog[index].Stone)
                items.Add(catalog[index] with { Count = 1 });
        }
    }

    private enum EffectKind { Status, Ban, Danger, Gimmick }

    private void AddEffect(EffectKind kind, byte id, bool next = false)
    {
        if (id == 0) return;
        if (!effectCache.TryGetValue((kind, id), out var value))
        {
            if (kind == EffectKind.Gimmick)
            {
                if (excel.GetSheet<DeepDungeon4GimmickEffectTransient>().TryGetRow(id, out var row))
                    value = new(row.Name.ExtractText(), row.Description.ExtractText());
            }
            else
            {
                DeepDungeonFloorEffectUI? ui = kind switch
                {
                    EffectKind.Status => excel.GetSheet<DeepDungeonStatus>().GetRowOrDefault(id)?.FloorEffectUI.ValueNullable,
                    EffectKind.Ban => excel.GetSheet<DeepDungeonBan>().GetRowOrDefault(id)?.FloorEffectUI.ValueNullable,
                    EffectKind.Danger => excel.GetSheet<DeepDungeonDanger>().GetRowOrDefault(id)?.FloorEffectUI.ValueNullable,
                    _ => null,
                };
                if (ui is { } row) value = new(row.Name.ExtractText(), row.Description.ExtractText());
            }
            effectCache[(kind, id)] = value;
        }
        if (!string.IsNullOrWhiteSpace(value.Name)) effects.Add(value with { Next = next });
    }

    private void CopyRooms(ref InstanceContentDeepDungeon state, uint localEntityId)
    {
        PlayerRoom = -1;
        // Pilgrim's Traverse effect 10 seals the map. Do not show stale rooms
        // from a previous floor while in the boss arena, either.
        if ((Dungeon == 4 && state.DeepDungeonGimmickEffectIdCurrent == 10) || state.LayoutInitializationType == 6)
        {
            Array.Clear(rooms);
            return;
        }
        var flags = state.MapData;
        for (var i = 0; i < rooms.Length; ++i) rooms[i] = Room(flags[i]);
        foreach (var member in state.Party)
        {
            var index = member.RoomIndex;
            if (member.EntityId != localEntityId || index is < 0 or >= 25 || !rooms[index].Revealed) continue;
            PlayerRoom = index;
            break;
        }
    }

    internal static LiveRoom Room(RoomFlags flags) => (flags & RoomFlags.Revealed) == 0 ? default :
        new(true, (flags & RoomFlags.Home) != 0, (flags & RoomFlags.Return) != 0, (flags & RoomFlags.Passage) != 0,
            (flags & RoomFlags.ConnectionN) != 0, (flags & RoomFlags.ConnectionS) != 0,
            (flags & RoomFlags.ConnectionW) != 0, (flags & RoomFlags.ConnectionE) != 0);
}
