using System.Numerics;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Services;
using GameAction = Lumina.Excel.Sheets.Action;

namespace DeepDelver;

internal enum Kind { Enemy, Chest, Exit, Return, Hoard, Ally, Marker }

internal readonly record struct Contact(Kind Kind, Vector2 Position, float Distance, string Name,
    uint NameId = 0, int Hp = -1, bool Targeted = false, bool Aggro = false, string Cast = "",
    float Seconds = 0, bool Interrupt = false, bool Aimed = false, float Rotation = 0,
    ulong ObjectId = 0, int Slot = -1);

internal sealed class Survey
{
    public readonly List<Contact> Contacts = new(80);
    internal readonly ThreatList Dangers = new();
    public readonly List<Vector2> Trail = new(160);
    public readonly List<Vector2> Marks = new(24);
    public Vector2 Origin;
    public float Facing;
    public int Hp, Threats, Chests;
    public Contact? Focus, Cast;
    private readonly Dictionary<uint, string> names = new();
    private readonly Dictionary<uint, string> actions = new();

    public void Clear()
    {
        Trail.Clear();
        Marks.Clear();
        HideContacts();
        names.Clear();
        actions.Clear();
    }

    internal void HideContacts()
    {
        Dangers.Clear();
        ResetScan();
    }

    private void ResetScan()
    {
        Contacts.Clear();
        Focus = Cast = null;
        Threats = Chests = 0;
    }

    public void Mark()
    {
        if (Marks.Exists(p => Vector2.DistanceSquared(p, Origin) < 1)) return;
        if (Marks.Count == 24) Marks.RemoveAt(0);
        Marks.Add(Origin);
    }

    public void Undo() { if (Marks.Count > 0) Marks.RemoveAt(Marks.Count - 1); }

    public void Move(Vector2 position, bool trail)
    {
        Origin = position;
        if (!trail) { Trail.Clear(); return; }
        if (Trail.Count > 0)
        {
            float d = Vector2.DistanceSquared(Trail[^1], position);
            if (d < 2.25f) return;
            if (d > 225) Trail.Clear();
        }
        if (Trail.Count == 160) Trail.RemoveAt(0);
        Trail.Add(position);
    }

    // EObjName rows, scoped to the Deep Dungeon director. Only targetable coffers are included.
    internal static Kind? Point(uint id) => id switch
    {
        2007187 or 2009506 or 2013286 or 2014755 => Kind.Return,
        2007188 or 2009507 or 2013287 or 2014756 => Kind.Exit,
        2007543 => Kind.Hoard,
        >= 2007190 and <= 2007196 or 2007357 or 2007358 or 2007257 or 2007258
            or >= 2009530 and <= 2009532 or >= 2014741 and <= 2014743 => Kind.Chest,
        _ => null
    };

    internal static int Health(ICharacter c) => c.MaxHp == 0 ? -1 : (int)Math.Min(100, (100L * c.CurrentHp + c.MaxHp - 1) / c.MaxHp);

    public void Scan(IObjectTable objects, IDataManager data, ITargetManager targets, ICharacter player, Config cfg)
    {
        ResetScan();
        var track = cfg.AutoHud && (cfg.ThreatMarkers || cfg.ThreatOverlay);
        Dangers.Begin();
        Move(new(player.Position.X, player.Position.Z), cfg.ShowTrail);
        Facing = player.Rotation;
        Hp = Health(player);
        var target = targets.Target?.GameObjectId ?? 0;
        var me = player.GameObjectId;
        foreach (var obj in objects)
        {
            var kind = obj.ObjectKind switch
            {
                ObjectKind.BattleNpc when cfg.ShowEnemies || cfg.ShowCasts || track => Kind.Enemy,
                ObjectKind.Treasure when cfg.ShowChests && obj.IsTargetable => Kind.Chest,
                ObjectKind.EventObj => Point(obj.BaseId),
                ObjectKind.Pc when obj.GameObjectId != me => Kind.Ally,
                _ => null
            };
            if (kind == null || (kind is Kind.Chest or Kind.Hoard && (!cfg.ShowChests || !obj.IsTargetable))) continue;
            var point = new Vector2(obj.Position.X, obj.Position.Z);
            var distance = Vector2.Distance(Origin, point);
            if (!float.IsFinite(distance) || distance > cfg.Range) continue;
            if (kind != Kind.Enemy)
            {
                if (kind == Kind.Chest) Chests++;
                Contacts.Add(new(kind.Value, point, distance, ""));
                continue;
            }
            if (obj is not IBattleNpc mob || !mob.IsTargetable || mob.IsDead ||
                (mob.StatusFlags & StatusFlags.Hostile) == 0) continue;
            var id64 = mob.GameObjectId;
            var selected = target == id64;
            bool casting = cfg.ShowCasts && mob.IsCasting && mob.TotalCastTime > mob.CurrentCastTime;
            var nameId = mob.NameId;
            bool danger = track && Guide.Enemy(nameId, 1).Length != 0;
            if (!cfg.ShowEnemies && !casting && !danger) continue;
            if (!names.TryGetValue(nameId, out var name))
            {
                name = mob.Name.TextValue;
                if (nameId != 0 && names.Count < 128) names[nameId] = name;
            }
            string spell = "";
            if (casting)
            {
                var id = mob.CastActionId;
                if (!actions.TryGetValue(id, out spell!))
                {
                    spell = data.GetExcelSheet<GameAction>().GetRowOrDefault(id)?.Name.ExtractText() ?? "";
                    if (spell.Length == 0) spell = $"#{id}";
                    if (actions.Count < 128) actions[id] = spell;
                }
            }
            var contact = new Contact(Kind.Enemy, point, distance, name, nameId, Health(mob),
                selected, mob.TargetObjectId == me, spell, casting ? mob.TotalCastTime - mob.CurrentCastTime : 0,
                casting && mob.IsCastInterruptible, casting && mob.CastTargetObjectId == me, mob.Rotation,
                id64, danger ? mob.ObjectIndex : -1);
            if (danger) Dangers.Add(contact);
            if (casting && (Cast == null || Priority(contact, Cast.Value))) Cast = contact;
            if (!cfg.ShowEnemies) continue;
            if (contact.Aggro) Threats++;
            if (Focus == null || selected || (!Focus.Value.Targeted && distance < Focus.Value.Distance)) Focus = contact;
            Contacts.Add(contact);
        }
        Dangers.Finish();
        foreach (var p in Marks)
        {
            float d = Vector2.Distance(p, Origin);
            if (d <= cfg.Range) Contacts.Add(new(Kind.Marker, p, d, ""));
        }
        Contacts.Sort(static (a,b) => a.Distance.CompareTo(b.Distance));
    }

    internal bool BossPair(int dungeon, int floor, out Contact grief, out Contact eater)
    {
        grief = eater = default;
        if (dungeon != 4 || floor != 99) return false;
        foreach (var c in Contacts)
        {
            if (c.Kind != Kind.Enemy || c.Hp <= 0) continue;
            if (c.NameId == 14037) grief = c;
            if (c.NameId == 14038) eater = c;
        }
        return grief.NameId != 0 && eater.NameId != 0;
    }

    internal static bool Priority(Contact a, Contact b) => a.Aimed != b.Aimed ? a.Aimed :
        a.Targeted != b.Targeted ? a.Targeted : a.Seconds < b.Seconds;
}
