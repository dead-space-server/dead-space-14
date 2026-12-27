// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.Doors;
using Content.Client.UserInterface.Systems.Alerts;
using Content.Client.UserInterface.Systems.DamageOverlays;
using Content.Shared.Alert;
using Content.Client.Weapons.Melee;
using Content.Client.Weapons.Ranged.Systems;
using Content.Shared.ActionBlocker;
using Content.Shared.CombatMode;
using Content.Shared.DeadSpace.Psychiatry;
using Content.Shared.Doors.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Physics;
using Content.Shared.Weapons.Hitscan.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Audio;
using Robust.Shared.Input;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Client.DeadSpace.Psychiatry;

public sealed partial class PsychiatryClientSystem
{
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private SharedCombatModeSystem _combat = default!;
    [Dependency] private ActionBlockerSystem _blocker = default!;

    private static readonly EntProtoId CartridgeTrace = "BulletPistolTrace";
    private static readonly ProtoId<AlertPrototype> Healthy = "HumanHealth";
    private static readonly ProtoId<AlertPrototype> Critical = "HumanCrit";
    private PursuitOverlay? _pursuit;
    private EntityUid? _fallen;
    private Angle _previousRotation;
    private float _recovery;
    private EntityUid? _injured;
    internal float ApparentInjury { get; private set; }
    internal bool ApparentCritical => ApparentInjury >= 1f;
    internal bool DoorIllusion => _pursuit?.VisibleDoor != null;
    internal Vector2? AttackerPosition => _pursuit?.WorldPosition;

    internal bool CanPursue(EntityUid subject, SchizophreniaComponent illness)
    {
        return subject == _player.LocalEntity && illness.Stage >= SchizophreniaStage.Simple && !illness.Relieved &&
               illness.Kind == PsychiatryIllnessKind.Schizophrenia && !IsPositronic(subject) &&
               TryComp<MobStateComponent>(subject, out var mob) && mob.CurrentState == MobState.Alive &&
               Transform(subject).GridUid != null && !_containers.IsEntityInContainer(subject);
    }

    internal bool StartPursuit(EntityUid subject, PsychiatryScarePrototype threat)
    {
        if (_pursuit != null || _injured != null || threat.AttackRange <= 0f ||
            !TryGetSubject(out var current, out var illness) || current != subject ||
            !CanPursue(subject, illness) || Transform(subject).GridUid is not { } grid ||
            !TryComp<MapGridComponent>(grid, out var map))
            return false;

        var pursuit = new PursuitOverlay(this, subject, (grid, map), threat);
        if (!pursuit.Place())
            return false;

        _pursuit = pursuit;
        _overlays.AddOverlay(pursuit);
        return true;
    }

    internal void UpdatePursuit(EntityUid subject, SchizophreniaComponent illness, float dt)
    {
        if (_pursuit == null && _injured == null)
            return;

        if (!CanPursue(subject, illness) || _injured != null && _injured != subject ||
            _pursuit is { } hunt && (hunt.Subject != subject || hunt.Grid.Owner != Transform(subject).GridUid))
        {
            EndPursuit();
            return;
        }

        if (_pursuit != null && !_pursuit.Advance(dt))
            RemoveAttacker();

        if (_injured != null && (_recovery -= dt) <= 0f)
            ClearInjury();
    }

    private void RemoveAttacker()
    {
        if (_pursuit == null)
            return;

        _pursuit.RestoreDoor();
        _overlays.RemoveOverlay(_pursuit);
        _pursuit = null;
        if (_injured != null && ApparentCritical)
            _recovery = 6f;
    }

    private void EndPursuit()
    {
        RemoveAttacker();
        ClearInjury();
    }

    private void ClearInjury()
    {
        if (_injured is not { } subject)
            return;

        _injured = null;
        ApparentInjury = 0f;
        _recovery = 0f;
        if (_fallen == subject && TryComp<SpriteComponent>(subject, out var sprite) &&
            sprite.Rotation.Equals(_previousRotation + Angle.FromDegrees(90)))
            _sprites.SetRotation((subject, sprite), _previousRotation);
        _fallen = null;
        if (_player.LocalEntity == subject && !TerminatingOrDeleted(subject))
            RefreshApparentHealth(subject);
    }

    private void RefreshApparentHealth(EntityUid subject)
    {
        _ui.GetUIController<DamageOverlayUiController>().RefreshLocal(subject);
        _ui.GetUIController<AlertsUIController>().SyncAlerts();
    }

    internal IReadOnlyDictionary<AlertKey, AlertState> LocalAlerts(IReadOnlyDictionary<AlertKey, AlertState> alerts)
    {
        if (_injured is not { } target || target != _player.LocalEntity ||
            !TryComp<MobStateComponent>(target, out var mob) || mob.CurrentState != MobState.Alive)
            return alerts;

        foreach (var (key, state) in alerts)
        {
            if (key.AlertType != Healthy)
                continue;

            var display = new Dictionary<AlertKey, AlertState>(alerts);
            if (ApparentCritical)
            {
                display.Remove(key);
                display.Add(_proto.Index(Critical).AlertKey, new AlertState { Type = Critical });
            }
            else
            {
                var stage = (short) Math.Clamp((int) MathF.Round(4f * ApparentInjury), 1, 4);
                display[key] = state with { Severity = Math.Max(state.Severity ?? (short) 0, stage) };
            }
            return display;
        }

        return alerts;
    }

    private void PerceivedHit(EntityUid subject, float amount)
    {
        _injured = subject;
        ApparentInjury = Math.Clamp(ApparentInjury + amount, 0f, 1f);
        _recovery = ApparentCritical ? 6f : 2.8f;
        if (ApparentCritical && TryComp<SpriteComponent>(subject, out var sprite) &&
            Math.Abs(sprite.Rotation.Theta) < 0.01)
        {
            _fallen = subject;
            _previousRotation = sprite.Rotation;
            _sprites.SetRotation((subject, sprite), _previousRotation + Angle.FromDegrees(90));
        }
        RefreshApparentHealth(subject);
    }

    internal bool TryStrikePursuer(MapCoordinates pointer, BoundKeyFunction key)
    {
        if (_pursuit is not { } hunt || !hunt.Visible ||
            key != EngineKeyFunctions.Use && key != EngineKeyFunctions.UseSecondary ||
            _player.LocalEntity != hunt.Subject || Transform(hunt.Subject).MapID != pointer.MapId ||
            !_combat.IsInCombatMode(hunt.Subject) ||
            Vector2.DistanceSquared(hunt.WorldPosition, pointer.Position) > 0.48f * 0.48f)
            return false;

        var user = hunt.Subject;
        if (!hunt.CanHit())
            return false;

        var guns = EntityManager.System<GunSystem>();
        if (guns.TryGetGun(user, out var gun) &&
            key == (gun.Comp.UseKey ? EngineKeyFunctions.Use : EngineKeyFunctions.UseSecondary))
        {
            if (!_blocker.CanAttack(user) || gun.Comp.NextFire > _timing.CurTime || guns.GetAmmoCount(gun.Owner) <= 0)
                return false;
        }
        else if (!EntityManager.System<MeleeWeaponSystem>().TryGetWeapon(user, out var weapon, out var melee) ||
                 melee.Attacking || melee.NextAttack > _timing.CurTime || !_blocker.CanAttack(user, weapon: (weapon, melee)) ||
                 Vector2.Distance(_xform.GetWorldPosition(user), hunt.WorldPosition) > melee.Range)
        {
            return false;
        }

        EndPursuit();
        return true;
    }

    private sealed partial class PursuitOverlay
    {
        private static readonly Vector2i[] Steps = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];
        private readonly PsychiatryClientSystem _owner;
        public readonly EntityUid Subject;
        public readonly Entity<MapGridComponent> Grid;
        private readonly PsychiatryScarePrototype _threat;
        private readonly Queue<Vector2i> _queue = new();
        private readonly Dictionary<Vector2i, Vector2i> _parents = new();
        private readonly Queue<Vector2i> _route = new();
        private Vector2i _destination;
        private Vector2 _position;
        private Vector2 _aim;
        private float _age;
        private float _repath;
        private float _cooldown = 1.15f;
        private const float MeleeWindup = 0.38f;
        private const float StrikeDuration = 0.23f;
        private float _windup;
        private float _strike;
        private float _stride;
        private EntityUid? _door;
        private Vector2 _doorCenter;
        private float _passage;
        private float _doorAge;
        private float _openTime;
        private float _closeTime;
        private DoorState _visual = DoorState.Closed;
        private bool _leaving;
        private float _leave;
        public bool Visible { get; private set; }

        public EntityUid? VisibleDoor
        {
            get
            {
                if (_door is not { } door || _owner.TerminatingOrDeleted(door) ||
                    _owner.Transform(door).GridUid != Grid.Owner)
                    return null;

                var point = _owner._xform.ToCoordinates(Grid.Owner, _owner._xform.GetMapCoordinates(door)).Position;
                return ClearLine(Target, false, point) ? door : null;
            }
        }

        public Vector2 WorldPosition => World(_position);

        private Vector2 World(Vector2 point) => _owner._xform.ToWorldPosition(new EntityCoordinates(Grid.Owner, point));
        private Vector2 Target => _owner._xform.ToCoordinates(Grid.Owner, _owner._xform.GetMapCoordinates(Subject)).Position;
        private static Vector2i Cell(Vector2 pos) => new((int) MathF.Floor(pos.X), (int) MathF.Floor(pos.Y));
        private static Vector2 Center(Vector2i tile) => (Vector2) tile + new Vector2(0.5f);

        private bool Passable(Vector2i tile, out EntityUid? door)
        {
            door = null;
            var map = _owner._map;
            if (!map.TryGetTileRef(Grid.Owner, Grid.Comp, tile, out var floor) || floor.Tile.IsEmpty)
                return false;

            var anchored = map.GetAnchoredEntities(Grid.Owner, Grid.Comp, tile);
            while (anchored.MoveNext(out var entry))
            {
                var uid = entry.Value;
                if (_owner.TryComp<DoorComponent>(uid, out var panel))
                {
                    if (panel.State == DoorState.Welded)
                        return false;
                    if (panel.State == DoorState.Closed)
                        door = uid;
                    else if (panel.State != DoorState.Open)
                        return false;
                    continue;
                }

                if (_owner.TryComp<PhysicsComponent>(uid, out var body) && body.CanCollide &&
                    (body.CollisionLayer & (int) CollisionGroup.MobMask) != 0)
                    return false;
            }
            return true;
        }

        public bool Place() => LoadRoute(true);

        private bool LoadRoute(bool spawning)
        {
            _route.Clear();
            _queue.Clear();
            _parents.Clear();
            var origin = Cell(Target);
            _destination = origin;
            var goal = Cell(_position);
            _queue.Enqueue(origin);
            _parents.Add(origin, origin);
            var count = 0;
            while (_queue.TryDequeue(out var current))
            {
                if (!spawning && current == goal)
                    break;

                foreach (var step in Steps)
                {
                    var next = current + step;
                    var offset = next - origin;
                    var distance = Math.Abs(offset.X) + Math.Abs(offset.Y);
                    if (distance > (spawning ? 9 : 13) || _parents.ContainsKey(next) ||
                        !Passable(next, out var door))
                        continue;

                    _parents.Add(next, current);
                    _queue.Enqueue(next);
                    if (spawning && distance >= 5 && door == null && _owner._random.Next(++count) == 0)
                        goal = next;
                }
            }

            if (spawning && count == 0 || !_parents.ContainsKey(goal))
                return false;
            if (spawning)
                _position = Center(goal);
            while (goal != origin)
            {
                goal = _parents[goal];
                _route.Enqueue(goal);
            }
            return true;
        }

        private bool ClearLine(Vector2 target, bool allowPassage, Vector2? doorway = null)
        {
            var start = doorway ?? _position;
            var samples = Math.Max(1, (int) MathF.Ceiling(Vector2.Distance(start, target) * 6f));
            var previous = doorway.HasValue ? Cell(start) : new Vector2i(int.MinValue, int.MinValue);
            for (var i = 0; i < samples; i++)
            {
                var tile = Cell(Vector2.Lerp(start, target, i / (float) samples));
                if (tile == previous)
                    continue;

                previous = tile;
                if (!Passable(tile, out var door) ||
                    door != null && !(allowPassage && door == _door && _doorAge >= _openTime * 0.65f))
                    return false;
            }
            return true;
        }

        public bool CanHit() => ClearLine(Target, true);

        public void RestoreDoor()
        {
            if (_door is { } uid && _visual != DoorState.Closed && !_owner.TerminatingOrDeleted(uid))
                _owner.EntityManager.System<DoorSystem>().DisplayLocalPassage(uid, DoorState.Closed);
            _visual = DoorState.Closed;
            _door = null;
        }

        private void UpdateDoor(float dt)
        {
            if (_door is not { } uid)
                return;
            _doorAge += dt;
            _passage -= dt;
            if (_passage <= 0f || !_owner.TryComp<DoorComponent>(uid, out var panel) || panel.State != DoorState.Closed)
            {
                RestoreDoor();
                return;
            }

            var state = _doorAge < _openTime ? DoorState.Opening
                : _passage <= _closeTime ? DoorState.Closing : DoorState.Open;
            if (state == _visual)
                return;

            _visual = state;
            _owner.EntityManager.System<DoorSystem>().DisplayLocalPassage(uid, state);
        }

        private void Approach(Vector2 point, ref float remaining)
        {
            var diff = point - _position;
            var length = diff.Length();
            var step = Math.Min(length, remaining);
            if (length > 0f)
                _position += diff * (step / length);
            _stride += step;
            remaining -= step;
        }

        private void Fire()
        {
            if (_owner._proto.Index(CartridgeTrace).TryComp<HitscanBasicVisualsComponent>(out var style, _owner._factory))
                _owner.EntityManager.System<GunSystem>().RenderLocalHitscan(style, new EntityCoordinates(Grid.Owner, _position), _aim);
        }

        public bool Advance(float dt)
        {
            _age += dt;
            _cooldown -= dt;
            _strike = Math.Max(0f, _strike - dt);
            UpdateDoor(dt);

            if (_owner.ApparentCritical)
                _leaving = true;

            if (_leaving)
                return Retreat(dt);

            if (_age > _threat.Duration)
                return false;

            var target = Target;
            var distance = Vector2.Distance(target, _position);
            if (distance > 12f)
                return false;

            Visible = ClearLine(target, true);
            var clearShot = Visible && (_door == null || ClearLine(target, false));
            var inDoorway = _door != null && Vector2.DistanceSquared(_position, _doorCenter) < 1.15f * 1.15f;
            var attackRange = inDoorway ? 0.65f : _threat.AttackRange;
            var canAttack = clearShot && distance <= attackRange;
            if (_windup > 0f)
            {
                _windup -= dt;
                if (_windup <= 0f && canAttack)
                {
                    _strike = StrikeDuration;
                    if (_threat.Ranged)
                        Fire();
                    if (_threat.Sound is { } sound)
                        _owner._audio.PlayStatic(sound, Subject, new EntityCoordinates(Grid.Owner, _position),
                            AudioParams.Default.WithVolume(-5f));

                    if (!_threat.Ranged || Vector2.DistanceSquared(target, _aim) < 0.7f * 0.7f)
                        _owner.PerceivedHit(Subject, _threat.ApparentDamage);
                }
                if (_owner.ApparentCritical)
                {
                    _leaving = true;
                    return Retreat(dt);
                }
                return true;
            }

            if (canAttack)
            {
                if (_cooldown <= 0f)
                {
                    _aim = target;
                    _windup = _threat.Ranged ? 0.24f : MeleeWindup;
                    _cooldown = _threat.AttackInterval;
                }
                return true;
            }

            if (_door != null && _doorAge < _openTime * 0.65f)
                return true;

            var remaining = _threat.Speed * Math.Min(dt, 0.18f);
            if (Visible && distance > 0.01f)
            {
                _route.Clear();
                var reach = Math.Max(0f, distance - (clearShot ? attackRange : 0.65f));
                remaining = Math.Min(remaining, reach);
                Approach(target, ref remaining);
                return true;
            }

            _repath -= dt;
            if (_route.Count == 0 || _repath <= 0f && _destination != Cell(target))
            {
                if (!LoadRoute(false))
                    return false;
                _repath = 0.18f;
            }

            while (remaining > 0f && _route.TryPeek(out var next))
            {
                if (!Passable(next, out var door))
                    return LoadRoute(false);

                if (door != null && door != _door && _owner.TryComp<DoorComponent>(door, out var panel))
                {
                    RestoreDoor();
                    _door = door;
                    _doorCenter = Center(next);
                    _openTime = (float) panel.OpeningAnimationTime.TotalSeconds;
                    _closeTime = (float) panel.ClosingAnimationTime.TotalSeconds;
                    _passage = _openTime + _closeTime + 0.75f;
                    _doorAge = 0f;
                    UpdateDoor(0f);
                    if (panel.OpenSound is { } open)
                        _owner._audio.PlayStatic(open, Subject, new EntityCoordinates(Grid.Owner, _doorCenter),
                            AudioParams.Default.WithVolume(-6f));
                    return true;
                }

                var waypoint = Center(next);
                Approach(waypoint, ref remaining);
                if (Vector2.DistanceSquared(waypoint, _position) < 0.00001f)
                    _route.Dequeue();
            }
            return true;
        }

        private bool Retreat(float dt)
        {
            _leave += dt;
            var target = Target;
            Visible = ClearLine(target, true);
            if (_leave >= 3.2f || Vector2.Distance(target, _position) >= 9f)
                return false;

            if (_door != null && _doorAge < _openTime * 0.65f)
                return true;

            var remaining = _threat.Speed * Math.Min(dt, 0.18f);
            var away = _position - target;
            if (away.LengthSquared() < 0.0001f)
                away = Vector2.UnitX;
            var step = Vector2.Normalize(away);
            var next = _position + step * Math.Max(remaining, 0.35f);
            if (Passable(Cell(next), out var door) &&
                (door == null || door == _door && _doorAge >= _openTime * 0.65f))
            {
                Approach(_position + step, ref remaining);
                return true;
            }

            if (door != null && door != _door && _owner.TryComp<DoorComponent>(door, out var panel))
            {
                RestoreDoor();
                _door = door;
                _doorCenter = Center(Cell(next));
                _openTime = (float) panel.OpeningAnimationTime.TotalSeconds;
                _closeTime = (float) panel.ClosingAnimationTime.TotalSeconds;
                _passage = _openTime + _closeTime + 0.75f;
                _doorAge = 0f;
                UpdateDoor(0f);
                return true;
            }

            foreach (var offset in Steps)
            {
                var tile = Cell(_position) + offset;
                if (!Passable(tile, out var block) ||
                    block != null && !(block == _door && _doorAge >= _openTime * 0.65f))
                    continue;
                var dest = Center(tile);
                if (Vector2.DistanceSquared(dest, target) <= Vector2.DistanceSquared(_position, target))
                    continue;
                Approach(dest, ref remaining);
                return true;
            }

            return true;
        }
    }
}
