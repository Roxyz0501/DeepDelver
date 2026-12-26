namespace DeepDelver;

/// <summary>Shortest path across revealed rooms with matching doors on both sides.</summary>
internal static class Pathfinder
{
    public static uint Route(IReadOnlyList<LiveRoom> rooms, int current)
    {
        if (rooms.Count != 25 || (uint)current >= 25 || !rooms[current].Revealed) return 0;
        Span<int> queue = stackalloc int[25];
        Span<uint> paths = stackalloc uint[25];
        paths.Clear();
        paths[current] = 1u << current;
        queue[0] = current;
        var tail = 1;
        for (var head = 0; head < tail; ++head)
        {
            var from = queue[head];
            var cell = rooms[from];
            if (cell.Passage) return paths[from];
            for (var side = 0; side < 4; ++side)
            {
                var to = side switch
                {
                    0 when cell.North && from >= 5 => from - 5,
                    1 when cell.South && from < 20 => from + 5,
                    2 when cell.West && from % 5 != 0 => from - 1,
                    3 when cell.East && from % 5 != 4 => from + 1,
                    _ => -1,
                };
                if (to < 0 || paths[to] != 0) continue;
                var next = rooms[to];
                if (!next.Revealed) continue;
                var connected = side switch
                {
                    0 => next.South,
                    1 => next.North,
                    2 => next.East,
                    _ => next.West,
                };
                if (!connected) continue;
                // Each nonzero path doubles as a visited flag, bounding the queue to 25.
                paths[to] = paths[from] | (1u << to);
                queue[tail++] = to;
            }
        }
        return 0;
    }
}
