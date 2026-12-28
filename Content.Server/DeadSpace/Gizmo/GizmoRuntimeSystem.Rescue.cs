// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;
using Ev = Content.Shared.DeadSpace.Gizmo.Script.GizmoEventKind;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Server.DeadSpace.Gizmo;

[RegisterComponent]
public sealed partial class GizmoShieldComponent : Component
{
    public EntityUid Robot;
}

[RegisterComponent]
public sealed partial class GizmoRescueComponent : Component
{
    public int Frequency;
    public EntityCoordinates Position;
    public TimeSpan Next;
    public int Pulses = 12;
}

public sealed partial class GizmoRuntimeSystem
{
    private TimeSpan _nextRescue;
    private void RescueTick(TimeSpan now)
    {
        if (now < _nextRescue)
            return;
        _nextRescue = now + TimeSpan.FromSeconds(1);
        var query = EntityQueryEnumerator<GizmoRescueComponent>();
        while (query.MoveNext(out var uid, out var sos))
        {
            if (sos.Next > now || sos.Pulses <= 0 || !sos.Position.IsValid(EntityManager))
                continue;
            sos.Next = now + TimeSpan.FromSeconds(5);
            sos.Pulses--;
            if (!_bands.TryGetValue(sos.Frequency, out var group))
                continue;
            var point = _transform.ToMapCoordinates(sos.Position);
            var message = new V($"SOS {point.X:F1} {point.Y:F1}");
            foreach (var target in group.Take(32).ToArray())
            {
                if (!TryComp<GizmoRuntimeComponent>(target, out var r) || r.Tripped || r.Suspended || r.OutOfPower ||
                    Transform(target).MapID != point.MapId || Restricted(target, "radio"))
                    continue;
                foreach (var part in PartsOf((target, r), Role.Radio))
                {
                    if ((int) Math.Round(r.Frequencies.GetValueOrDefault(part, DefaultFrequency) * 10) != sos.Frequency)
                        continue;
                    if (!SpendGlobal(ref _signalsRemaining))
                        return;
                    Enqueue(target, Ev.Signal, part, "signal", message, sender: "SOS", position: sos.Position);
                    break;
                }
            }
        }
    }

    private void ShieldHit(Entity<GizmoShieldComponent> shield, ref DamageModifyEvent args)
    {
        var uid = shield.Comp.Robot;
        if (!TryComp<GizmoRuntimeComponent>(uid, out var r) || !TryComp<GizmoCaseComponent>(uid, out var body) ||
            r.Barrier != shield.Owner)
            return;
        body.Armor = Math.Max(0, body.Armor - Math.Max(0, (float) args.Damage.GetTotal().Double()));
        if (body.Armor <= 0)
        {
            body.Guard = false;
            Dirty(uid, body);
            DropGuard(r);
            _movement.RefreshMovementSpeedModifiers(uid);
            Enqueue(uid, Ev.Event, "shielddown");
        }
    }

    private void DropGuard(GizmoRuntimeComponent r)
    {
        if (r.Barrier is { } shield && !TerminatingOrDeleted(shield))
            QueueDel(shield);
        r.Barrier = null;
    }

    private void SyncGuard(Device dev, GizmoCaseComponent body)
    {
        var r = dev.Comp;
        if (!body.Guard || r.Suspended || r.OutOfPower || r.Tripped || _container.IsEntityInContainer(dev) ||
            !r.Hardware.Contains("Guard"))
        {
            DropGuard(r);
            return;
        }
        if (r.Barrier is { } existing && !TerminatingOrDeleted(existing))
            return;
        var field = SpawnAttachedTo("GizmoGuardField", new EntityCoordinates(dev.Owner, new Vector2(0, -0.65f)));
        Comp<GizmoShieldComponent>(field).Robot = dev.Owner;
        r.Barrier = field;
    }

    private void AnnounceWinner(Device dev)
    {
        var r = dev.Comp;
        r.RaceDeadline = default;
        var best = r.BestLaps.Where(k => !TerminatingOrDeleted(k.Key)).MinBy(k => k.Value);
        if (!best.Key.IsValid())
            return;
        r.Winner = Name(best.Key);
        Enqueue(dev, Ev.Event, "winner", "value", new V(r.Winner), best.Key);
        _popup.PopupEntity(Loc.GetString("gizmo-race-winner", ("robot", best.Key), ("time", $"{best.Value:F2}")), dev);
    }
}
