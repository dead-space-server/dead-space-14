// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using System.Linq;
using Content.Client.Gameplay;
using Content.Client.DeadSpace.Wizard.Runes;
using Content.Shared.Actions;
using Content.Shared.Botany.Items.Components;
using Content.Shared.Changeling.Systems;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Humanoid;
using Content.Shared.Item;
using Content.Shared.Materials;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Wall;
using Robust.Client.State;
using Content.Client.UserInterface.Controls;
using Robust.Client.UserInterface.Controls;
using Content.Client.UserInterface.Systems.Actions;
using Content.Client.UserInterface.Systems.Actions.Controls;
using Content.Shared.Actions.Components;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.Interaction;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

using Content.Client.DeadSpace.AbilityPreview;
using Content.Shared.DeadSpace.Venus;

namespace Content.Client.DeadSpace.Changeling;

public sealed partial class ChangelingAbsoluteEyeSystem
{
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private SharedInteractionSystem _reach = default!;

    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedChangelingShadowSystem _shade = default!;

    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private IStateManager _state = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private ChangelingDevourSystem _devour = default!;

    private bool Suitable(EntityUid viewer, EntityUid target, string id, ChangelingVitalsComponent? vitals)
    {
        if (AbilityReadout.PlantSkill(id, out var skill))
            return EntityManager.System<SharedVenusSystem>().Suitable(viewer, target, skill);
        if (target == viewer || !Exists(target))
            return false;
        var mob = HasComp<MobStateComponent>(target);
        var alive = mob && _mobs.IsAlive(target);
        var person = TryComp<HumanoidAppearanceComponent>(target, out var humanoid);
        if (humanoid?.Species == "IPC" && (id.StartsWith("ActionChangelingSting", StringComparison.Ordinal) ||
            id is "ActionChangelingDevour" or "ActionChangelingInspectLocus" or "ActionChangelingRecordFauna" or
                "ActionChangelingEatOrganic" or "ActionChangelingCompel" or "ActionChangelingDisarmMind" or
                "ActionChangelingTendonThread" or "ActionChangelingHamstring"))
            return false;
        var prototype = MetaData(target).EntityPrototype;
        switch (id)
        {
            case "ActionChangelingRecordFauna":
                if (person || prototype == null || prototype.ID == "MobCatSyndy")
                    return false;
                var form = _prototypes.EnumerateParents(prototype, includeSelf: true)
                    .Select(parent => _prototypes.TryIndex<GeneticFormPrototype>(parent.ID, out var animal) ? animal : null)
                    .FirstOrDefault(animal => animal != null) ?? _prototypes.EnumeratePrototypes<GeneticFormPrototype>()
                        .FirstOrDefault(animal => animal.AlternateBodies.Contains(new EntProtoId(prototype.ID)));
                return form != null && ChangelingSkills.AllowedFauna.Contains(form.Animal) &&
                    vitals?.Animals.Any(animal => animal.Id == form.Animal.Id) != true;
            case "ActionChangelingOccupy":
                return _mobs.IsDead(target) && (person || prototype?.ID == "MobMonkey") &&
                    !ChangelingSkills.IsIpc(EntityManager, target) && !HasComp<ChangelingEvolutionComponent>(target);
            case "ActionChangelingDrainGenome":
                return person && (_mobs.IsCritical(target) || _mobs.IsDead(target)) &&
                    !ChangelingSkills.IsIpc(EntityManager, target) && !HasComp<ChangelingEvolutionComponent>(target);
            case "ActionChangelingRecruit":
                return person && alive && !ChangelingSkills.IsIpc(EntityManager, target) &&
                    !HasComp<ChangelingEvolutionComponent>(target);
            case "ActionChangelingDevour":
                return _devour.CanDevour(viewer, target, showPopup: false);
            case "ActionChangelingBreach":
                return HasComp<WallComponent>(target) && prototype != null && ChangelingSkills.Breakable(_prototypes, prototype);
            case "ActionChangelingInspectLocus":
                return mob && person;
            case "ActionChangelingEatOrganic":
                if (Transform(target).Anchored)
                    return false;
                if (mob)
                    return !person && _mobs.IsDead(target) && HasComp<ButcherableComponent>(target);
                if (HasComp<EdibleComponent>(target) || HasComp<SeedComponent>(target))
                    return true;
                return (TryComp<PhysicalCompositionComponent>(target, out var mat) ||
                    prototype != null && prototype.TryComp<PhysicalCompositionComponent>(out mat, _factory)) &&
                    mat.MaterialComposition.Keys.Any(ChangelingSkills.OrganicMaterials.Contains);
            case "ActionChangelingShieldShove":
                return alive && vitals?.Shell == true;
            case "ActionChangelingLendFace":
                return person && alive && !ChangelingSkills.IsIpc(EntityManager, target) &&
                    !HasComp<ChangelingEvolutionComponent>(target) &&
                    (vitals?.Masquerade == true || _transform.InRange(viewer, target, 1.6f));
            case "ActionChangelingCompel":
                return person && alive && !HasComp<ChangelingCompelledComponent>(target) &&
                    !HasComp<ChangelingCompelledComponent>(viewer);
            case "ActionChangelingDisarmMind":
                return person && alive && _hands.TryGetActiveItem(target, out _) &&
                    (_reach.InRangeUnobstructed(viewer, target, 1.5f) ||
                        TryComp<ChangelingCompelledComponent>(target, out var link) && link.Source == viewer);
            case "ActionChangelingStingDna":
                return person;
            case "ActionChangelingInhale":
                return mob && !_mobs.IsDead(target) && !_transform.InRange(viewer, target, 0.69f);
            case "ActionChangelingSpear":
            case "ActionChangelingJaws":
            case "ActionChangelingShadowSnare":
                return mob && !_mobs.IsDead(target);
            default:
                return alive;
        }
    }

    private const string ShieldPass = "changeling-diamond";
    private static readonly ProtoId<ShaderPrototype> ShieldShader = "ChangelingDiamond";

    private void OnDiamond(Entity<ChangelingDiamondComponent> ent, ref ComponentStartup args)
    {
        if (TryComp<SpriteComponent>(ent, out var sprite))
            _sprites.SetPostShader(sprite, new SpriteComponent.PostShaderArgs(ShieldPass, _prototypes.Index(ShieldShader).Instance()));
    }

    private void OnDiamondRemoved(Entity<ChangelingDiamondComponent> ent, ref ComponentShutdown args)
    {
        if (TryComp<SpriteComponent>(ent, out var sprite))
            _sprites.RemovePostShader(sprite, ShieldPass);
    }

    private sealed partial class SkillOverlay(ChangelingAbsoluteEyeSystem sys) : AbilityOverlay(sys._clyde, sys._timing)
    {
        public override OverlaySpace Space => OverlaySpace.WorldSpace | OverlaySpace.WorldSpaceBelowFOV;
        private static readonly Color Shadow = Color.FromHex("#cfafffcb");
        private static readonly Color Link = Color.FromHex("#fa9ec6e0");

        private List<SharedChangelingShadowSystem.ShadowLight>? _lights;
        private readonly HashSet<Vector2i> _shadows = [];
        private readonly List<Vector2> _outline = new(256);
        private TimeSpan _refresh;
        private EntityUid _caster;
        private EntityUid _grid;
        private Vector2i _origin;
        private string? _skill;
        private bool _canCast;
        private TimeSpan _nextCheck;
        private EntityUid _lastAction;
        private EntityUid _lastViewer;
        private MapCoordinates _lastCursor;
        private MapCoordinates _lastTarget;
        private bool _canHit;
        private readonly float[] _fan = new float[ChangelingSkills.FanAngles.Length];

        protected override void Draw(in OverlayDrawArgs args)
        {
            if (sys._player.LocalEntity is not { } viewer)
                return;
            var from = sys._transform.GetMapCoordinates(viewer);
            if (from.MapId != args.MapId)
                return;
            var handle = args.WorldHandle;
            if (args.Space == OverlaySpace.WorldSpaceBelowFOV)
            {
                DrawStrikes(args);
                return;
            }
            DrawField(args, viewer, from);
            if (sys.TryComp<ChangelingShadowBoundComponent>(viewer, out var bound) &&
                sys.Exists(bound.Anchor) && sys._transform.GetMapCoordinates(bound.Anchor).MapId == args.MapId)
                Outline(handle, bound.Anchor, bound.Tiles, Shadow);
            var threads = sys.EntityQueryEnumerator<ChangelingThreadComponent>();
            while (threads.MoveNext(out var caught, out var thread))
            {
                var point = sys._transform.GetMapCoordinates(caught);
                if (point.MapId != args.MapId || thread.End <= sys._timing.CurTime)
                    continue;

                var pos = point.Position;
                for (var i = -1; i <= 1; i++)
                {
                    var y = i * 0.16f;
                    Line(handle, pos + new Vector2(-0.31f, y - 0.09f), pos + new Vector2(0.31f, y + 0.09f), Link);
                    Line(handle, pos + new Vector2(-0.31f, y + 0.09f), pos + new Vector2(0.31f, y - 0.09f), Link);
                }
            }

            var links = sys.EntityQueryEnumerator<ChangelingCompelledComponent>();
            while (links.MoveNext(out var victim, out var link))
            {
                if (viewer != victim && viewer != link.Source || !sys.Exists(link.Source))
                    continue;

                var to = sys._transform.GetMapCoordinates(viewer == victim ? link.Source : victim);
                if (to.MapId != args.MapId)
                    continue;
                Line(handle, from.Position, to.Position, Link.WithAlpha(0.55f));
                Ring(handle, to.Position, 0.43f, Link);
            }

            if (PreviewAction(sys._ui, out var aiming) is not { } uid ||
                !sys.TryComp<ActionComponent>(uid, out var action) || action.AttachedEntity != viewer ||
                sys.MetaData(uid).EntityPrototype?.ID is not { } id || !AbilityReadout.IsSkill(id))
                return;
            var center = from.Position;
            var radius = AbilityReadout.Radius(id);
            var shadow = id.StartsWith("ActionChangelingShadow", StringComparison.Ordinal);
            if (!sys.TryComp<TargetActionComponent>(uid, out var target))
            {
                if (shadow)
                {
                    ShowShadows(handle, viewer, from, id, (int) radius);
                    Ring(handle, center, radius, _canCast ? Shadow : Invalid);
                }
                else if (radius > 0)
                {
                    Area(handle, center, radius, Effect);
                    if (id == "ActionChangelingStomp")
                        Ring(handle, center, 2, Invalid);
                }
                return;
            }

            var range = id == "ActionChangelingLendFace" &&
                sys.CompOrNull<ChangelingVitalsComponent>(viewer)?.Masquerade != true ? 1.6f : target.Range;
            if (range <= 0)
                return;
            if (shadow)
                ShowShadows(handle, viewer, from, id, (int) range);
            var tone = shadow ? Shadow : Aim;
            RuneCircleArt.DrawRing(sys._clyde, handle, center, range, 1.5f,
                Math.Clamp((int) (range * 8), 12, 96), 0.55f, Seconds * 0.08f, tone.WithAlpha(0.48f));
            if (id == "ActionChangelingDisarmMind")
                Ring(handle, center, 1.5f, Link);
            if (!aiming || !sys._input.MouseScreenPosition.IsValid)
                return;

            var cursor = sys._eyes.PixelToMap(sys._input.MouseScreenPosition);
            if (cursor.MapId != args.MapId)
                return;
            if (sys._timing.CurTime >= _nextCheck || _lastAction != uid || _lastViewer != viewer ||
                cursor.MapId != _lastCursor.MapId || Vector2.DistanceSquared(cursor.Position, _lastCursor.Position) > 0.04f)
            {
                _lastAction = uid;
                _lastViewer = viewer;
                _lastCursor = cursor;
                _nextCheck = sys._timing.CurTime + TimeSpan.FromSeconds(0.06);
                _canHit = CheckTarget(viewer, uid, action, id, shadow, ref cursor);
                _lastTarget = cursor;
                if (id == "ActionChangelingSpearFan" && Vector2.DistanceSquared(cursor.Position, center) > 0.001f)
                    MeasureFan(from, Vector2.Normalize(cursor.Position - center));
            }
            else if (sys.HasComp<EntityTargetActionComponent>(uid))
                cursor = _lastTarget;
            var valid = _canHit;
            var delta = cursor.Position - center;
            if (delta.LengthSquared() < 0.04f)
            {
                Reticle(handle, cursor.Position, false);
                return;
            }
            var dir = Vector2.Normalize(delta);
            var color = valid ? Aim : Invalid;
            switch (id)
            {
                case "ActionChangelingHurlDebris":
                    Lane(handle, center, dir, 8, 0.24f, color);
                    break;
                case "ActionChangelingBeam":
                    Lane(handle, center, dir, 8, 0.85f, color);
                    break;
                case "ActionChangelingRush":
                    Lane(handle, center, dir, ChangelingSkills.RushRange, 0.6f, color);
                    break;
                case "ActionChangelingSpearFan":
                    for (var i = 0; i < _fan.Length; i++)
                        Lane(handle, center, new Angle(ChangelingSkills.FanAngles[i]).RotateVec(dir), _fan[i], 0.55f, color);
                    break;
                case "ActionChangelingMonsterSweep":
                    var half = MathF.Acos(0.18f);
                    var last = center;
                    for (var i = 0; i <= 30; i++)
                    {
                        var next = center + new Angle(half * (i / 15f - 1f)).RotateVec(dir) * 2;
                        Line(handle, last, next, color);
                        last = next;
                    }
                    Line(handle, last, center, color);
                    break;
                default:
                    DrawPath(handle, center, cursor.Position, range, radius, color);
                    if (id == "ActionChangelingShieldShove")
                    {
                        var lastPoint = center;
                        for (var i = 0; i <= 28; i++)
                        {
                            var next = center + new Angle(Math.PI * (i / 14d - 1) / 3).RotateVec(dir) * 2.25f;
                            Line(handle, lastPoint, next, color);
                            lastPoint = next;
                        }
                        Line(handle, lastPoint, center, color);
                    }
                    break;
            }
            Reticle(handle, cursor.Position, valid);
        }

        private bool CheckTarget(EntityUid viewer, EntityUid uid, ActionComponent action, string id, bool shadow,
            ref MapCoordinates cursor)
        {
            sys.TryComp<ChangelingVitalsComponent>(viewer, out var vitals);
            var valid = action.Enabled && !AbilityReadout.OnCooldown(action);
            if (AbilityReadout.PlantSkill(id, out var skill))
                valid &= sys.TryComp<VenusMotherComponent>(viewer, out var plant) &&
                    !plant.Blooming && plant.Water >= VenusMotherComponent.Cost(skill) && (plant.Planted || plant.Stage == 3) &&
                    (skill != VenusSkill.Leap || !plant.Braced);
            else
                valid &= ChangelingSkills.Reserve(sys.EntityManager, viewer) >= ChangelingSkills.UltimateCost(id);
            if (sys.TryComp<ActionRequireSatiationComponent>(uid, out var charge))
                valid &= sys.TryComp<SatiationComponent>(viewer, out var supply) &&
                    sys._satiation.GetValueOrNull((viewer, supply), charge.Satiation) is { } amount && amount >= charge.Amount;
            if (valid && sys.TryComp<ActionRequireMouthUncoveredComponent>(uid, out var mouth))
            {
                var attempt = new IngestionAttemptEvent(mouth.Slots);
                sys.RaiseLocalEvent(viewer, ref attempt);
                valid = !attempt.Cancelled;
            }
            if (sys.TryComp<EntityTargetActionComponent>(uid, out var entityTarget))
            {
                if (sys._state.CurrentState is GameplayStateBase screen && screen.GetClickedEntity(cursor) is { } hit)
                {
                    cursor = sys._transform.GetMapCoordinates(hit);
                    valid &= sys._actions.ValidateEntityTarget(viewer, hit, (uid, entityTarget)) &&
                        sys.Suitable(viewer, hit, id, vitals);
                }
                else
                    valid = false;
            }
            else if (sys.TryComp<WorldTargetActionComponent>(uid, out var location))
            {
                valid &= sys._actions.ValidateWorldTarget(viewer, sys._transform.ToCoordinates(cursor), (uid, location));
            }
            if (valid && id is "ActionChangelingSidestep" or "ActionChangelingHonkWall" or
                "ActionChangelingPeelTrap" or "ActionChangelingMimeDouble")
            {
                valid = sys._map.TryFindGridAt(cursor, out var grid, out var comp) &&
                    sys._map.TryGetTileRef(grid, comp, sys._transform.ToCoordinates(grid, cursor), out var tile) &&
                    !tile.Tile.IsEmpty && !sys._turf.IsTileBlocked(tile, CollisionGroup.Impassable | CollisionGroup.InteractImpassable);
            }
            if (shadow && valid)
            {
                valid = sys.Exists(_grid) && _shadows.Contains(sys._transform.ToCoordinates(_grid, cursor).Position.Floored()) &&
                    sys._shade.HasShadow<PointLightComponent>(sys._transform.ToCoordinates(_grid, cursor), _lights);
            }
            return valid;
        }

        private void MeasureFan(MapCoordinates from, Vector2 dir)
        {
            for (var i = 0; i < _fan.Length; i++)
            {
                var ray = new Angle(ChangelingSkills.FanAngles[i]).RotateVec(dir);
                var low = 0;
                var high = 20;
                while (low < high)
                {
                    var mid = (low + high + 1) / 2;
                    var point = new MapCoordinates(from.Position + ray * (mid * 0.25f), from.MapId);
                    if (sys._reach.InRangeUnobstructed(from, point, 5.01f))
                        low = mid;
                    else
                        high = mid - 1;
                }
                _fan[i] = low * 0.25f;
            }
        }

        private void ShowShadows(DrawingHandleWorld handle, EntityUid viewer, MapCoordinates from, string id, int reach)
        {
            if (!sys._map.TryFindGridAt(from, out var grid, out var comp))
            {
                _canCast = false;
                _grid = EntityUid.Invalid;
                return;
            }

            var here = sys._transform.ToCoordinates(grid, from);
            var origin = here.Position.Floored();
            if (_caster != viewer || _grid != grid || _skill != id || _origin != origin || _refresh <= sys._timing.CurTime)
            {
                _caster = viewer;
                _grid = grid;
                _skill = id;
                _origin = origin;
                _refresh = sys._timing.CurTime + TimeSpan.FromSeconds(0.2);
                _shadows.Clear();
                _outline.Clear();
                _lights = sys._shade.Lights<PointLightComponent>(from, reach);
                if (id == "ActionChangelingShadowRealm")
                {
                    var lights = _lights;
                    _canCast = sys._shade.RealmLight(here, lights).Shadow;
                    if (!_canCast)
                        return;

                    for (var x = -reach; x <= reach; x++)
                    for (var y = -reach; y <= reach; y++)
                    {
                        var cell = origin + new Vector2i(x, y);
                        var point = new EntityCoordinates(grid, cell.X + 0.5f, cell.Y + 0.5f);
                        if (Vector2.DistanceSquared(here.Position, point.Position) <= reach * reach &&
                            sys._reach.InRangeUnobstructed(viewer, point, reach) &&
                            sys._shade.RealmLight(point, lights).Shadow)
                            _shadows.Add(cell);
                    }
                }
                else
                {
                    _shadows.UnionWith(sys._shade.ConnectedTiles<PointLightComponent>(viewer, (grid, comp), reach, _lights));
                    if (!sys._shade.HasShadow<PointLightComponent>(here, _lights))
                        _shadows.Remove(origin);
                }
                BuildOutline(_shadows);
            }

            if (_outline.Count == 0)
                return;
            handle.SetTransform(sys._transform.GetWorldMatrix(grid));
            handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, _outline, Shadow);
            handle.SetTransform(Matrix3x2.Identity);
        }

        private void Outline(DrawingHandleWorld handle, EntityUid grid, HashSet<Vector2i> cells, Color color)
        {
            _boundEdges.Clear();
            BuildOutline(cells, _boundEdges);
            if (_boundEdges.Count == 0)
                return;
            handle.SetTransform(sys._transform.GetWorldMatrix(grid));
            handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, _boundEdges, color);
            handle.SetTransform(Matrix3x2.Identity);
        }

        private readonly List<Vector2> _boundEdges = new(128);

        private void BuildOutline(HashSet<Vector2i> cells, List<Vector2>? vertices = null)
        {
            vertices ??= _outline;
            foreach (var cell in cells)
            {
                var a = new Vector2(cell.X, cell.Y);
                var b = a + Vector2.One;
                if (!cells.Contains(cell + new Vector2i(0, -1)))
                    Edge(a, a + Vector2.UnitX);
                if (!cells.Contains(cell + new Vector2i(-1, 0)))
                    Edge(a, a + Vector2.UnitY);
                if (!cells.Contains(cell + new Vector2i(1, 0)))
                    Edge(b, a + Vector2.UnitX);
                if (!cells.Contains(cell + new Vector2i(0, 1)))
                    Edge(b, a + Vector2.UnitY);
            }

            void Edge(Vector2 start, Vector2 end)
            {
                var side = new Vector2(start.Y - end.Y, end.X - start.X) * 0.02f;
                vertices.Add(start + side);
                vertices.Add(start - side);
                vertices.Add(end + side);
                vertices.Add(end + side);
                vertices.Add(start - side);
                vertices.Add(end - side);
            }
        }

    }
}
