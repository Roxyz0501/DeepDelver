using System.Numerics;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;

namespace DeepDelver;

internal readonly record struct Threat(Contact Enemy, int Number, string Title, Vector3 Head = default, bool Valid = false);

// Keep identity separate from presentation order. A target change must never swap two labels.
internal sealed class ThreatList
{
    internal const int Capacity = 24;
    private readonly Threat[] items = new Threat[Capacity];
    private readonly ulong[] owners = new ulong[Capacity];
    internal int Count { get; private set; }
    internal Threat this[int i] => items[i];
    internal bool Positioned { get; private set; }
    internal int NumberOf(ulong objectId)
    {
        if (objectId == 0) return 0;
        for (int i = 0; i < Count; ++i)
            if (items[i].Valid && items[i].Enemy.ObjectId == objectId) return items[i].Number;
        return 0;
    }

    internal void Begin()
    {
        Positioned = false;
        Array.Clear(items, 0, Count);
        Count = 0;
    }

    internal void Clear() { Begin(); Array.Clear(owners); }

    private static int Rank(Contact c) => c.Targeted ? 0 : c.Aimed ? 1 : c.Aggro ? 2 :
        c.Seconds > 0 ? 3 : 4;

    private static bool Ahead(Contact a, Contact b) => Rank(a) != Rank(b) ? Rank(a) < Rank(b) :
        a.Distance != b.Distance ? a.Distance < b.Distance : a.ObjectId < b.ObjectId;

    internal void Add(Contact c)
    {
        if (c.ObjectId is 0 or 0xE0000000 || c.Slot < 0) return;
        int index = Count;
        for (int i = 0; i < Count; i++)
        {
            if (items[i].Enemy.ObjectId == c.ObjectId) return;
            if (index == Count && Ahead(c, items[i].Enemy)) index = i;
        }
        if (index == Capacity) return;
        Count = Math.Min(Capacity, Count + 1);
        for (int i = Count - 1; i > index; --i) items[i] = items[i-1];
        items[index] = new(c, 0, "");
    }

    internal void Finish()
    {
        uint used = 0;
        for (int i = 0; i < Count; ++i)
        {
            int k = Array.IndexOf(owners, items[i].Enemy.ObjectId);
            if (k < 0) continue;
            items[i] = items[i] with { Number = k+1 };
            used |= 1u << k;
        }
        Array.Clear(owners);
        for (int i = 0; i < Count; ++i)
        {
            if (items[i].Number == 0)
            {
                int k = BitOperations.TrailingZeroCount(~used);
                used |= 1u << k;
                items[i] = items[i] with { Number = k+1 };
            }
            var c = items[i].Enemy;
            owners[items[i].Number-1] = c.ObjectId;
            items[i] = items[i] with { Title = $"{c.Name}    {c.Distance:0}y" };
        }
    }

    // Refresh the handful of known slots on the framework thread. Never retain a game pointer.
    internal void Refresh(IObjectTable objects, bool markers)
    {
        Positioned = markers;
        var length = objects.Length;
        for (int i = 0; i < Count; ++i)
        {
            var t = items[i];
            var e = t.Enemy;
            items[i] = t with { Valid = false };
            if (e.Slot >= length || objects[e.Slot] is not IBattleNpc mob ||
                mob.GameObjectId != e.ObjectId || mob.NameId != e.NameId || mob.IsDead ||
                !mob.IsTargetable || (mob.StatusFlags & StatusFlags.Hostile) == 0) continue;
            var head = Vector3.Zero;
            if (markers)
            {
                float radius = mob.HitboxRadius;
                head = mob.Position;
                head.Y += float.IsFinite(radius) ? Math.Clamp(1.1f + radius * 1.15f, 1.85f, 5.5f) : 2;
                if (!float.IsFinite(head.X) || !float.IsFinite(head.Y) || !float.IsFinite(head.Z)) continue;
            }
            items[i] = t with { Valid = true, Head = head };
        }
    }
}
