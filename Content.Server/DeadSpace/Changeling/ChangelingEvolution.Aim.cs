// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.Physics;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;

namespace Content.Server.DeadSpace.Changeling;

[RegisterComponent]
public sealed partial class ChangelingObservedAimComponent : Component
{
    public Vector2 Direction;
    public TimeSpan Updated;
}

public sealed partial class ChangelingEvolutionSystem
{
    [Dependency] private SharedPhysicsSystem _physics = default!;
    private TimeSpan _nextAimSnapshot;

    private void InitializeAim()
    {
        SubscribeNetworkEvent<ChangelingAimSample>(OnAimSample);
    }

    private bool IsAimingGun(EntityUid shooter)
        => _mobs.IsAlive(shooter) && TryComp<LimbAimComponent>(shooter, out var aim) && aim.Aiming &&
            _hands.TryGetActiveItem(shooter, out var item) && HasComp<GunComponent>(item.Value);

    private void OnAimSample(ChangelingAimSample message, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } shooter || !IsAimingGun(shooter))
            return;

        var direction = message.Direction;
        if (!float.IsFinite(direction.X) || !float.IsFinite(direction.Y) || direction.LengthSquared() is < 0.9f or > 1.1f)
            return;

        var aim = EnsureComp<ChangelingObservedAimComponent>(shooter);
        if (_timing.CurTime - aim.Updated < TimeSpan.FromSeconds(0.06))
            return;
        aim.Direction = Vector2.Normalize(direction);
        aim.Updated = _timing.CurTime;
    }

    private void UpdateAim(TimeSpan now)
    {
        if (now < _nextAimSnapshot)
            return;
        _nextAimSnapshot = now + TimeSpan.FromSeconds(0.1);
        var viewers = EntityQueryEnumerator<ChangelingAbsoluteEyeComponent, ActorComponent>();
        while (viewers.MoveNext(out var viewer, out _, out var actor))
        {
            var center = _transform.GetMapCoordinates(viewer);
            var rays = new List<ChangelingAimRay>();
            foreach (var shooter in _lookup.GetEntitiesInRange<ChangelingObservedAimComponent>(center, 11))
            {
                if (shooter.Owner == viewer || now - shooter.Comp.Updated > TimeSpan.FromSeconds(0.35) ||
                    !IsAimingGun(shooter.Owner) ||
                    !_interaction.InRangeUnobstructed(viewer, shooter.Owner, 11, collisionMask: CollisionGroup.Opaque))
                    continue;

                var from = _transform.GetWorldPosition(shooter.Owner);
                var direction = shooter.Comp.Direction;
                var ray = new CollisionRay(from, direction, (int) CollisionGroup.Opaque);
                var distance = 10f;
                foreach (var hit in _physics.IntersectRay(center.MapId, ray, distance, shooter.Owner, returnOnFirstHit: true))
                    distance = Math.Min(distance, hit.Distance);
                rays.Add(new ChangelingAimRay(from, from + direction * distance));
            }
            RaiseNetworkEvent(new ChangelingAimSnapshot(center.MapId, rays.ToArray()), actor.PlayerSession);
        }
    }
}
