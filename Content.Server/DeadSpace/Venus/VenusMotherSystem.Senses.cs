// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Venus;
using Content.Shared.Explosion;
using Content.Shared.Movement.Components;
using Robust.Shared.Map;
using Robust.Shared.Player;

namespace Content.Server.DeadSpace.Venus;

public sealed partial class VenusMotherSystem
{
    private void InitializeSenses()
    {
        SubscribeLocalEvent<VenusMotherComponent, BeforeExplodeEvent>(OnBlast);
    }

    private void OnBlast(Entity<VenusMotherComponent> ent, ref BeforeExplodeEvent args)
    {
        Comp<VenusLifeComponent>(ent).DeafUntil = _time.CurTime + TimeSpan.FromSeconds(10);
        ShowChoice(ent, "venus-deaf");
    }

    private void Sense(Entity<VenusMotherComponent> ent, VenusLifeComponent life)
    {
        if (_time.CurTime < life.NextSense)
            return;
        life.NextSense = _time.CurTime + TimeSpan.FromSeconds(0.75);
        var origin = _transform.GetMapCoordinates(ent);
        var observers = new List<ICommonSession>();
        if (TryComp<ActorComponent>(ent, out var self))
            observers.Add(self.PlayerSession);

        foreach (var body in life.Gardeners.Values)
        {
            if (!TryComp<VenusServantComponent>(body, out var link))
                continue;
            if (link.Pending != null && link.Until <= _time.CurTime)
                ClearButton(body, link);
            if (link.Gift == VenusGift.Senses && _mobs.IsAlive(body) && _transform.InRange(body, ent.Owner, 6f) &&
                TryComp<ActorComponent>(body, out var actor))
                observers.Add(actor.PlayerSession);
        }
        if (observers.Count == 0)
            return;

        var steps = new List<MapCoordinates>();
        if ((ent.Comp.Planted || ent.Comp.Braced) && _time.CurTime >= life.DeafUntil &&
            Transform(ent).GridUid is { } grid)
        {
            var next = new Dictionary<EntityUid, Vector2>();
            foreach (var mob in _lookup.GetEntitiesInRange<InputMoverComponent>(origin, 9f))
            {
                if (mob.Owner == ent.Owner || Transform(mob).GridUid != grid ||
                    HasComp<VenusServantComponent>(mob) || _containers.IsEntityOrParentInContainer(mob.Owner) ||
                    !_mobs.IsAlive(mob.Owner))
                    continue;

                var at = _transform.GetMapCoordinates(mob);
                var local = Transform(mob).LocalPosition;
                next[mob.Owner] = local;
                if (!life.Positions.TryGetValue(mob.Owner, out var old) ||
                    !DetectStep(Vector2.DistanceSquared(old, local), Vector2.DistanceSquared(origin.Position, at.Position),
                        mob.Comp.Sprinting))
                    continue;
                steps.Add(at);
            }
            life.Positions = next;
        }
        else
            life.Positions.Clear();

        if (steps.Count != 0)
        {
            var packet = new VenusPulseEvent(steps.ToArray(), []);
            foreach (var observer in observers)
                RaiseNetworkEvent(packet, observer);
        }
        if (self == null)
            return;
        var marks = new List<Vector2>();
        var query = EntityQueryEnumerator<VenusConsumerComponent>();
        while (query.MoveNext(out var eater, out var marker))
        {
            if (marker.MarkUntil <= _time.CurTime || !_mobs.IsAlive(eater))
                continue;
            var at = _transform.GetMapCoordinates(eater);
            var delta = at.Position - origin.Position;
            if (origin.MapId == at.MapId && delta.LengthSquared() > 0.1f)
                marks.Add(Vector2.Normalize(delta));
        }
        if (marks.Count > 0)
            RaiseNetworkEvent(new VenusPulseEvent([], marks.ToArray()), self.PlayerSession);
    }

    internal static bool DetectStep(float movementSquared, float rangeSquared, bool sprinting) =>
        movementSquared > 0.01f && rangeSquared <= (sprinting ? 81 : 9);
}
