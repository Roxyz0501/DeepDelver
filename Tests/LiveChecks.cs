using FFXIVClientStructs.FFXIV.Client.Game.InstanceContent;
using Lumina;
using RoomFlags = FFXIVClientStructs.FFXIV.Client.Game.InstanceContent.InstanceContentDeepDungeon.RoomFlags;

namespace DeepDelver;

internal static class LiveChecks
{
    internal static bool Populate(Live live)
    {
        var state = Sample();
        return live.Copy(ref state, 101);
    }

    private static InstanceContentDeepDungeon Sample()
    {
        var state = new InstanceContentDeepDungeon
        {
            DeepDungeonId = 4, Floor = 79, ContentTimeLeft = 622.55f, WeaponLevel = 99, ArmorLevel = 97,
            HoardCount = 3, PassageProgress = 2, ReturnProgress = 3,
            DeepDungeonStatusId = 2, DeepDungeonBanId = 2, DeepDungeonDangerId = 1,
            DeepDungeonGimmickEffectIdCurrent = 3, DeepDungeonGimmickEffectIdNext = 10,
        };
        state.Party[0].EntityId = 101;
        state.Party[0].RoomIndex = 12;
        state.MapData[7] = RoomFlags.Revealed | RoomFlags.Return | RoomFlags.ConnectionS;
        state.MapData[11] = RoomFlags.Revealed | RoomFlags.Home | RoomFlags.ConnectionE;
        state.MapData[12] = RoomFlags.Revealed | RoomFlags.ConnectionE | RoomFlags.ConnectionW | RoomFlags.ConnectionN;
        state.MapData[13] = RoomFlags.Revealed | RoomFlags.ConnectionW | RoomFlags.ConnectionS;
        state.MapData[18] = RoomFlags.Revealed | RoomFlags.Passage | RoomFlags.ConnectionN;
        for (var i = 0; i < state.Items.Length; i++)
        {
            state.Items[i].Count = (byte)(i % 4);
            state.Items[i].Flags = (byte)(i == 14 ? 2 : i % 4 == 0 ? 0 : 1);
        }
        state.Magicite[0] = 2;
        state.Magicite[1] = 3;
        return state;
    }

    internal static int Run(GameData? data = null)
    {
        var assertions = 0;
        void Check(bool ok)
        {
            ++assertions;
            if (!ok) throw new InvalidOperationException($"Live snapshot check {assertions} failed.");
        }

        Check(Live.ToSeconds(60.1f) == 61 && Live.ToSeconds(3600f) == 3600);
        Check(Live.ToSeconds(float.NaN) == -1 && Live.ToSeconds(float.PositiveInfinity) == -1);
        Check(Live.ToSeconds(0) == -1 && Live.ToSeconds(-3) == -1 && Live.ToSeconds(99999f) == -1);
        for (var raw = 0; raw < 256; raw++)
        {
            var room = Live.Room((RoomFlags)raw);
            if (raw < 128) Check(room == default);
            else
            {
                Check(room.Revealed && room.Home == ((raw & 64) != 0) && room.Return == ((raw & 16) != 0)
                    && room.Passage == ((raw & 32) != 0));
                Check(room.North == ((raw & 1) != 0) && room.South == ((raw & 2) != 0)
                    && room.West == ((raw & 4) != 0) && room.East == ((raw & 8) != 0));
            }
        }
        // Exercise all start/destination pairs on a fully connected, cyclic 5x5 map.
        var grid = new LiveRoom[25];
        var open = new LiveRoom(true, false, false, false, true, true, true, true);
        Array.Fill(grid, open);
        Check(Pathfinder.Route([], 0) == 0 && Pathfinder.Route(grid, -1) == 0 && Pathfinder.Route(grid, 25) == 0);
        Check(Pathfinder.Route(grid, 12) == 0);
        for (var goal = 0; goal < grid.Length; ++goal)
        {
            grid[goal] = open with { Passage = true };
            for (var source = 0; source < grid.Length; ++source)
            {
                var path = Pathfinder.Route(grid, source);
                var steps = Math.Abs(source / 5 - goal / 5) + Math.Abs(source % 5 - goal % 5);
                Check(System.Numerics.BitOperations.PopCount(path) == steps + 1);
                Check((path & (1u << source)) != 0 && (path & (1u << goal)) != 0);
            }
            grid[goal] = open;
        }
        Array.Clear(grid);
        grid[4] = open;
        grid[5] = open with { Passage = true };
        Check(Pathfinder.Route(grid, 4) == 0); // No wrap from east to west.
        grid[4] = default;
        grid[6] = open with { West = false };
        grid[7] = open;
        Check(Pathfinder.Route(grid, 7) == 0);
        grid[6] = open with { East = false };
        Check(Pathfinder.Route(grid, 7) == 0);
        grid[6] = open with { Revealed = false };
        Check(Pathfinder.Route(grid, 7) == 0 && Pathfinder.Route(grid, 6) == 0);
        grid[6] = open;
        Check(Pathfinder.Route(grid, 7) == ((1u << 7) | (1u << 6) | (1u << 5)));
        grid[5] = grid[5] with { Revealed = false };
        Check(Pathfinder.Route(grid, 7) == 0);
        if (data == null) return assertions;

        var live = new Live(null, data.Excel);
        Check(!live.InDungeon && !live.Read(101));
        Check(live.Catalog(0).Count == 0 && live.Catalog(5).Count == 0 && live.DungeonName(-1) == "");
        for (byte id = 1; id <= 4; id++)
        {
            var catalog = live.Catalog(id);
            Check(ReferenceEquals(catalog, live.Catalog(id)));
            Check(!string.IsNullOrWhiteSpace(live.DungeonName(id)));
            Check(catalog.Count == (id == 1 ? 16 : id == 2 ? 20 : 19));
            Check(catalog.Select(i => (i.Id, i.Stone)).Distinct().Count() == catalog.Count);
            foreach (var item in catalog)
            {
                Check(item.Id > 0 && !string.IsNullOrWhiteSpace(item.Name));
                Check(!string.IsNullOrWhiteSpace(item.Description) && !item.Description.Contains("gnum109"));
            }
            var state = Sample();
            state.DeepDungeonId = id;
            state.Floor = (byte)(id == 1 ? 200 : 100);
            Check(live.Copy(ref state, 101) && live.Dungeon == id && live.Floor == state.Floor);
            Check(live.Items.Count == (id == 1 ? 16 : 18) && live.Effects.Count == (id == 4 ? 5 : 3));
            state.Floor++;
            Check(!live.Copy(ref state, 101));
            state.Floor = 0;
            Check(!live.Copy(ref state, 101));
        }

        var sample = Sample();
        Check(Populate(live) && live.Floor == 79 && live.Seconds == 623);
        Check(live.Armor == 97 && live.Weapon == 99 && live.Hoards == 3);
        Check(live.PassageProgress == 2 && live.ReturnProgress == 3);
        Check(live.PlayerRoom == 12 && live.Rooms[18].Passage && live.Rooms[7].Return && live.Rooms[11].Home);
        Check(Pathfinder.Route(live.Rooms, live.PlayerRoom) == ((1u << 12) | (1u << 13) | (1u << 18)));
        Check(live.Items[3] is { Count: 3, Usable: true } && live.Items[14].Active && live.Items[^1].Stone);
        Check(live.Effects.Count(e => e.Next) == 1 && live.Effects.All(e => !string.IsNullOrWhiteSpace(e.Name)));
        sample.DeepDungeonGimmickEffectIdCurrent = 10;
        Check(live.Copy(ref sample, 101) && live.PlayerRoom == -1 && live.Rooms.All(r => r == default));
        sample.DeepDungeonGimmickEffectIdCurrent = 0;
        sample.DeepDungeonStatusId = sample.DeepDungeonBanId = sample.DeepDungeonDangerId = byte.MaxValue;
        sample.Magicite.Fill(byte.MaxValue);
        Check(live.Copy(ref sample, 999) && live.PlayerRoom == -1 && live.Effects.Count == 1 && live.Items.Count == 16);
        sample.Party[0].RoomIndex = -1;
        Check(live.Copy(ref sample, 101) && live.PlayerRoom == -1);
        sample.Party[0].RoomIndex = 25;
        Check(live.Copy(ref sample, 101) && live.PlayerRoom == -1);
        sample.DeepDungeonId = 5;
        Check(!live.Copy(ref sample, 101));
        return assertions;
    }
}
