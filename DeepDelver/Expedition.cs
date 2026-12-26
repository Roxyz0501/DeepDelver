namespace DeepDelver;

// A set ends every ten floors. Some last sets end in a reward room, not a boss.
internal static class Route
{
    public static int Last(int dungeon) => dungeon == 1 ? 200 : 100;
    public static int End(int floor) => ((floor + 9) / 10) * 10;
    public static int Boss(int dungeon, int floor)
    {
        int end = End(floor);
        return end < Last(dungeon) ? end : dungeon is 1 or 2 ? 0 : end - 1;
    }

    public static int PerFloor(int dungeon, int floor, int remaining, int reserve)
    {
        var boss = Boss(dungeon, floor);
        var count = (boss == 0 ? End(floor) : boss) - floor;
        if (remaining < 0 || count <= 0) return -1;
        return Math.Max(0, remaining - (boss == 0 ? 0 : reserve * 60)) / count;
    }

    public static string Time(int seconds) => seconds < 0 ? "--:--" : $"{seconds / 60:00}:{seconds % 60:00}";
    public static string Key(int dungeon, int floor) => $"{dungeon}/{End(floor)}";
}

// Monotonic observation times keep split durations independent of clock and time zone changes.
internal sealed class Expedition
{
    private long start, entered;
    private bool dead;
    private DateTimeOffset started;
    private Guid id;
    private readonly List<int> splits = new(10);
    public int Dungeon { get; private set; }
    public int First { get; private set; }
    public int Floor { get; private set; }
    public int Deaths { get; private set; }
    public int Elapsed { get; private set; }
    public int Here { get; private set; }
    public bool Completed { get; private set; }
    public bool Active => Floor != 0;
    public IReadOnlyList<int> Splits => splits;

    public bool NewSet(int dungeon, int floor) => Active &&
        (dungeon != Dungeon || Route.End(floor) != Route.End(Floor) || floor < Floor);

    public bool Observe(int dungeon, int floor, bool isDead, long now, DateTimeOffset utc)
    {
        if (Completed) return false;
        if (!Active)
        {
            id = Guid.NewGuid();
            Dungeon = dungeon;
            First = floor;
            started = utc;
            start = now;
        }
        var changed = Floor != floor;
        Elapsed = (int)((now - start) / 1000);
        if (changed)
        {
            if (Active)
            {
                splits.Add(Elapsed - (int)((entered - start) / 1000));
                for (int i = Floor + 1; i < floor; i++) splits.Add(0);
            }
            Floor = floor;
            entered = now;
        }
        Here = Elapsed - (int)((entered - start) / 1000);
        if (isDead && !dead) Deaths++;
        dead = isDead;
        return changed;
    }

    public Run? Finish(bool cleared)
    {
        if (!Active || Completed) return null;
        Completed = true;
        return new Run(id, started, Dungeon, First, Floor, Elapsed, Deaths, cleared, [.. splits, Here]);
    }
}
