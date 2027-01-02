// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.Inventory;
using Robust.Shared.Map;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Maths;
using Robust.Shared.Physics.Components;
using Robust.Shared.Utility;
using System.Numerics;
using Robust.Client.ResourceManagement;

namespace Content.Client.DeadSpace.Gizmo;

public sealed partial class GizmoItemVisualsSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private PointLightSystem _lights = default!;

    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IResourceCache _cache = default!;

    public override void Shutdown()
    {
        _overlays.RemoveOverlay<GizmoHudOverlay>();
        base.Shutdown();
    }

    private void OnCaseState(Entity<GizmoCaseComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateRobot(ent);
        if (ent.Comp.Kind == GizmoCaseKind.Manipulator)
            SetState(ent, "arm" + ent.Comp.Facing + (ent.Comp.Loaded ? "-loaded" : "") + (ent.Comp.Moving ? "-moving" : ""));
        else if (ent.Comp.Kind is GizmoCaseKind.Turret or GizmoCaseKind.DirectionalMine)
        {
            var name = ent.Comp.Kind == GizmoCaseKind.Turret ? "turret" : "directionalmine";
            SetState(ent, ent.Comp.Facing == 0 ? name : name + ent.Comp.Facing);
        }
    }

    private readonly Dictionary<EntityUid, (string Pose, float Time)> _moving = new();
    private readonly List<EntityUid> _finished = new();
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private SharedTransformSystem _xform = default!;
    private readonly Dictionary<EntityUid, int> _bobbing = new();
    private static readonly string[] BobLayers = ["gizmo-eyes", "gizmo-panel", "gizmo-stripe", "gizmo-tens", "gizmo-units", "gizmo-plate", "gizmo-badge", "gizmo-siren"];

    private readonly Dictionary<EntityUid, Direction> _holding = new();
    private static readonly ResPath FacePath = new("_DeadSpace/Objects/Gizmo/faces.rsi");

    private static Color Paint(string code) => code switch
    {
        "red" or "security" => Color.FromHex("#fa5366"),
        "green" or "medical" => Color.FromHex("#66f5ae"),
        "blue" => Color.FromHex("#4eafff"),
        "violet" or "science" => Color.FromHex("#ba87ff"),
        "service" => Color.FromHex("#a5e45a"),
        "cargo" => Color.FromHex("#cd9763"),
        _ => Color.Gold,
    };

    private void GripPosition(EntityUid uid, SpriteComponent sprite)
    {
        var dir = (_xform.GetWorldRotation(uid) + _eye.CurrentEye.Rotation).GetCardinalDir();
        if (_holding.TryGetValue(uid, out var previous) && previous == dir)
            return;
        _holding[uid] = dir;
        var (dx, dy) = MetaData(uid).EntityPrototype?.ID switch
        {
            "GizmoRobotWalker" => (10, -5),
            "GizmoRobotWheel" => (8, -3),
            "GizmoRobotSpider" => (11, -6),
            "GizmoRobotMedic" => (11, -7),
            "GizmoDrone" => (9, -6),
            "GizmoDroneManta" => (8, -5),
            "GizmoDroneOrb" => (7, -6),
            _ => (9, -5),
        };
        var x = dir switch { Direction.West => -dx - 2, Direction.East => dx + 2, Direction.North => -dx, _ => dx };
        _sprite.LayerSetOffset((uid, sprite), "gizmo-grip", new Vector2(x, dy + (dir == Direction.North ? 3 : 0)) / 32);
    }

    private static readonly ResPath KitPath = new("_DeadSpace/Objects/Gizmo/kits.rsi");

    private static readonly ResPath MedicPath = new("_DeadSpace/Objects/Gizmo/medic.rsi");
    private static readonly ResPath EquipmentPath = new("_DeadSpace/Objects/Gizmo/equipment.rsi");
    private readonly Dictionary<EntityUid, EntityUid> _restraints = new();
    private readonly Dictionary<EntityUid, EntityUid> _reverseLights = new();
    private readonly HashSet<EntityUid> _pendingSeats = new();

    private void RemoveRestraint(EntityUid uid)
    {
        if (_restraints.Remove(uid, out var rest) && !TerminatingOrDeleted(rest))
            QueueDel(rest);
    }

    private readonly Dictionary<EntityUid, Dictionary<string, (SpriteComponent.Layer Layer, Vector2 Offset, bool Visible)>> _medics = new();

    private void OnSeatStart(Entity<GizmoMedicComponent> ent, ref ComponentStartup args)
    {
        _medics.TryAdd(ent.Owner, new());
        _pendingSeats.Add(ent.Owner);
    }

    private void OnSeatState(Entity<GizmoMedicComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (TryComp<SpriteComponent>(ent, out var sprite))
            _sprite.LayerSetRsi((ent.Owner, sprite), "gizmo-seat", MedicPath, ent.Comp.Reclined ? "flat" : "seat");
        _pendingSeats.Add(ent.Owner);
    }

    private void OnSeatShutdown(Entity<GizmoMedicComponent> ent, ref ComponentShutdown args)
    {
        _medics.Remove(ent.Owner);
        _pendingSeats.Remove(ent.Owner);
        RemoveRestraint(ent.Owner);
        if (_reverseLights.Remove(ent.Owner, out var light) && !TerminatingOrDeleted(light))
            QueueDel(light);
    }

    private void UpdateReverseLight(EntityUid uid, bool reversing)
    {
        if (_reverseLights.TryGetValue(uid, out var light) && TryComp<PointLightComponent>(light, out var lamp))
        {
            if (lamp.Enabled != reversing)
                _lights.SetEnabled(light, reversing, lamp);
            return;
        }

        if (!reversing)
            return;

        light = SpawnAttachedTo(null, new EntityCoordinates(uid, new Vector2(0, 0.55f)));
        _reverseLights[uid] = light;
        lamp = EnsureComp<PointLightComponent>(light);
        _lights.SetColor(light, Color.FromHex("#ff3226"), lamp);
        _lights.SetRadius(light, 1.25f, lamp);
        _lights.SetEnergy(light, 1.2f, lamp);
    }

    private void UpdateMedicVisuals()
    {
        foreach (var (uid, saved) in _medics)
        {
            var reversing = TryComp<PhysicsComponent>(uid, out var body) && body.LinearVelocity != Vector2.Zero &&
                Vector2.Dot(body.LinearVelocity, _xform.GetWorldRotation(uid).ToWorldVec()) < -0.05f;
            UpdateReverseLight(uid, reversing);
            var target = _restraints.GetValueOrDefault(uid, uid);
            if (TryComp<SpriteComponent>(target, out var lights) &&
                _sprite.LayerMapTryGet((target, lights), "gizmo-reverse", out var reverse, false) &&
                lights.LayerData[reverse].Visible != reversing)
                _sprite.LayerSetVisible((target, lights), reverse, reversing);

            if (!TryComp<InventorySlotsComponent>(uid, out var inventory) ||
                !inventory.VisualLayerKeys.TryGetValue("head", out var keys) || keys.Count == 0 ||
                !TryComp<SpriteComponent>(uid, out var sprite) || !TryComp<GizmoMedicComponent>(uid, out var medic))
            {
                if (saved.Count > 0)
                    saved.Clear();
                continue;
            }

            var dir = (_xform.GetWorldRotation(uid) + _eye.CurrentEye.Rotation).GetCardinalDir();
            var x = dir switch { Direction.West => 8, Direction.East => -8, _ => 0 };
            foreach (var key in keys)
            {
                if (!_sprite.LayerMapTryGet((uid, sprite), key, out var index, false))
                    continue;
                var layer = sprite.LayerData[index];
                if (!saved.TryGetValue(key, out var original) || original.Layer != layer)
                    saved[key] = original = (layer, layer.Offset, layer.Visible);
                var offset = original.Offset + new Vector2(x / 32f, 0);
                if (layer.Offset != offset)
                    _sprite.LayerSetOffset((uid, sprite), index, offset);
                var visible = original.Visible && !medic.Occupied;
                if (layer.Visible != visible)
                    _sprite.LayerSetVisible((uid, sprite), index, visible);
            }
        }
    }

    private void UpdateRestraint(EntityUid uid, GizmoCaseComponent body)
    {
        if (!TryComp<SpriteComponent>(uid, out var sprite))
            return;
        if (!TryComp<GizmoMedicComponent>(uid, out var seat))
            return;
        if (!seat.Occupied)
        {
            RemoveRestraint(uid);
            SetMedicLights(uid, sprite, seat.Reclined, body.SirenLights);
            return;
        }

        if (!_restraints.TryGetValue(uid, out var rest) || TerminatingOrDeleted(rest))
        {
            rest = SpawnAttachedTo(null, new EntityCoordinates(uid, Vector2.Zero));
            _restraints[uid] = rest;
            Entity<SpriteComponent?> front = (rest, EnsureComp<SpriteComponent>(rest));
            _sprite.SetDrawDepth(front, (int) Content.Shared.DrawDepth.DrawDepth.OverMobs);
            _sprite.LayerMapReserve(front, "belt");
        }

        Entity<SpriteComponent?> robot = (rest, Comp<SpriteComponent>(rest));
        _sprite.LayerSetRsi(robot, "belt", MedicPath, seat.Reclined ? "harness" : "restraint");
        _sprite.LayerSetVisible(robot, "belt", true);
        var index = _sprite.LayerMapReserve(robot, "visor");
        _sprite.LayerSetVisible(robot, index, body.Eyes != "");
        if (body.Eyes != "")
            _sprite.LayerSetRsi(robot, index, FacePath, "medic-" + body.Eyes);
        UpdateBeacon(uid, sprite, "medic", "");
        if (_sprite.LayerMapTryGet((uid, sprite), "gizmo-reverse", out var reverse, false))
            _sprite.LayerSetVisible((uid, sprite), reverse, false);
        SetMedicLights(rest, Comp<SpriteComponent>(rest), seat.Reclined, body.SirenLights);
    }

    private void SetMedicLights(EntityUid uid, SpriteComponent sprite, bool reclined, string siren)
    {
        Entity<SpriteComponent?> robot = (uid, sprite);
        var index = _sprite.LayerMapReserve(robot, "gizmo-reverse");
        var state = reclined ? "reverse-bed" : "reverse";
        if (sprite.LayerData[index].State.Name != state)
        {
            _sprite.LayerSetRsi(robot, index, MedicPath, state);
            sprite.LayerSetShader(index, "unshaded");
        }
        UpdateBeacon(uid, sprite, "medic", siren);
    }

    private void UpdateBeacon(EntityUid uid, SpriteComponent sprite, string profile, string lights)
    {
        Entity<SpriteComponent?> robot = (uid, sprite);
        if (lights != "")
        {
            var lamp = _sprite.LayerMapReserve(robot, "gizmo-siren");
            var state = profile + "-" + lights;
            if (sprite.LayerData[lamp].State.Name != state)
            {
                _sprite.LayerSetRsi(robot, lamp, EquipmentPath, state);
                sprite.LayerSetShader(lamp, "unshaded");
            }
            _sprite.LayerSetVisible(robot, lamp, true);
        }
        else if (_sprite.LayerMapTryGet(robot, "gizmo-siren", out var hidden, false))
            _sprite.LayerSetVisible(robot, hidden, false);
    }

    private void UpdateRobot(Entity<GizmoCaseComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;
        Entity<SpriteComponent?> robot = (ent.Owner, sprite);
        var body = ent.Comp;
        void Show(string key, string state, bool visible, Color color, bool face = false)
        {
            if (!visible && !_sprite.LayerMapTryGet(robot, key, out _, false))
                return;
            var index = _sprite.LayerMapReserve(robot, key);
            _sprite.LayerSetVisible(robot, index, visible);
            if (!visible)
                return;
            _sprite.LayerSetRsi(robot, index, face ? FacePath : KitPath, state);
            _sprite.LayerSetColor(robot, index, color);
        }

        Show("gizmo-pose", "show-" + body.Pose, body.Pose != "", Color.White);
        if (body.Pose != "" && !_moving.ContainsKey(ent))
            _moving[ent] = (body.Pose, 0);
        for (var i = 0; i < body.Projections.Length; i++)
        {
            var key = i switch { 0 => "gizmo-stage0", 1 => "gizmo-stage1", 2 => "gizmo-stage2", _ => "gizmo-stage3" };
            var state = body.Projections[i];
            Show(key, "show-" + state, state != "", Color.White);
            if (state == "")
                continue;
            _sprite.LayerSetOffset(robot, key, new Vector2(body.ProjectionX[i], body.ProjectionY[i]) / 32);
            _sprite.LayerSetRotation(robot, key, Angle.FromDegrees(body.ProjectionAngle[i]));
        }
        var profile = GizmoSiren.Profile(MetaData(ent).EntityPrototype?.ID);
        if (profile != null && profile != "medic")
            UpdateBeacon(ent.Owner, sprite, profile, body.SirenLights);

        if (body.Kind != GizmoCaseKind.Robot)
            return;
        var model = profile ?? "robot";
        if (model == "medic")
            _pendingSeats.Add(ent.Owner);
        Show("gizmo-stripe", "trim", body.Paint != "steel" || body.Guard, body.Guard ? Color.Cyan : Paint(body.Paint));
        Show("gizmo-panel", model + "-panel", body.PanelColor != "steel", Paint(body.PanelColor), true);
        Show("gizmo-eyes", model + "-" + body.Eyes, body.Eyes != "", Color.White, true);
        var number = body.FleetNumber;
        Show("gizmo-plate", "plate", number >= 0, Color.White, true);
        Show("gizmo-tens", "digit0" + number / 10, number >= 0, Color.White, true);
        Show("gizmo-units", "digit1" + number % 10, number >= 0, Color.White, true);
        Show("gizmo-badge", "badge-" + body.Badge, body.Badge != "", Paint(body.Badge), true);
        if (body.Badge != "")
            _sprite.LayerSetOffset(robot, "gizmo-badge", new Vector2(number >= 0 ? -8f / 32 : 0, 0));
        if (model is "drone" or "manta" or "orb" or "walker" or "spider")
        {
            if (body.Eyes == "" && body.PanelColor == "steel" && body.Paint == "steel" && !body.Guard && number < 0 && body.Badge == "" && body.SirenLights == "")
                _bobbing.Remove(ent.Owner);
            else
                _bobbing[ent.Owner] = -1;
        }
        var grip = _sprite.LayerMapReserve(robot, "gizmo-grip");
        _sprite.LayerSetVisible(robot, grip, body.Grip != "");
        if (body.Grip != "")
        {
            _sprite.LayerSetTexture(robot, grip, _sprite.GetPrototypeIcon(body.Grip).Default);
            _sprite.LayerSetScale(robot, grip, new Vector2(0.55f));
            GripPosition(ent.Owner, sprite);
        }
        else
            _holding.Remove(ent.Owner);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);
        foreach (var uid in _pendingSeats)
        {
            if (_medics.ContainsKey(uid) && !TerminatingOrDeleted(uid) && TryComp<GizmoCaseComponent>(uid, out var seatBody))
                UpdateRestraint(uid, seatBody);
        }
        _pendingSeats.Clear();
        UpdateMedicVisuals();
        if (_bobbing.Count > 0)
        {
            _finished.Clear();
            foreach (var (uid, previous) in _bobbing)
            {
                if (!TryComp<SpriteComponent>(uid, out var sprite) || !HasComp<GizmoCaseComponent>(uid) ||
                    !_sprite.LayerMapTryGet((uid, sprite), "movement", out var movement, false))
                {
                    _finished.Add(uid);
                    continue;
                }
                var frame = sprite.LayerData[movement].AnimationFrame;
                if (frame == previous)
                    continue;
                _bobbing[uid] = frame;
                foreach (var key in BobLayers)
                {
                    if (!_sprite.LayerMapTryGet((uid, sprite), key, out var index, false))
                        continue;
                    var x = key == "gizmo-badge" && Comp<GizmoCaseComponent>(uid).FleetNumber >= 0 ? -8 : 0;
                    _sprite.LayerSetOffset((uid, sprite), index, new Vector2(x, -frame) / 32);
                }
            }
            foreach (var uid in _finished)
                _bobbing.Remove(uid);
        }
        if (_holding.Count > 0)
        {
            _finished.Clear();
            foreach (var uid in _holding.Keys)
            {
                if (!TryComp<SpriteComponent>(uid, out var heldSprite) || !TryComp<GizmoCaseComponent>(uid, out var item) || item.Grip == "")
                    _finished.Add(uid);
                else
                    GripPosition(uid, heldSprite);
            }
            foreach (var uid in _finished)
                _holding.Remove(uid);
        }
        if (_moving.Count == 0)
            return;
        _finished.Clear();
        foreach (var (uid, pose) in _moving)
        {
            if (!TryComp<SpriteComponent>(uid, out var sprite) || !TryComp<GizmoCaseComponent>(uid, out var body))
            {
                _finished.Add(uid);
                continue;
            }
            var t = Math.Min(1, pose.Time + frameTime);
            var y = MathF.Sin(t * MathF.PI);
            var x = MathF.Sin(t * MathF.Tau * 2);
            var delta = pose.Pose switch
            {
                "bow" => new Vector2(0, -0.09f * y),
                "jump" => new Vector2(0, 0.23f * y),
                "dance" => new Vector2(0.12f * x, 0.08f * Math.Abs(x)),
                "salute" => new Vector2(0, 0.07f * y),
                "wave" => new Vector2(0.06f * x, 0),
                _ => Vector2.Zero,
            };
            var done = t >= 1 || body.Pose != pose.Pose;
            if (body.Kind == GizmoCaseKind.Robot)
            {
                _sprite.SetOffset((uid, sprite), done ? Vector2.Zero : delta);
                if (pose.Pose == "hat" && _sprite.LayerMapTryGet((uid, sprite), "head", out var head, false))
                    _sprite.LayerSetOffset((uid, sprite), head, new Vector2(0, done ? 0 : y * 0.15f));
            }
            if (done)
                _finished.Add(uid);
            else
                _moving[uid] = (pose.Pose, t);
        }
        foreach (var uid in _finished)
            _moving.Remove(uid);
    }

    public override void Initialize()
    {
        base.Initialize();
        UpdatesAfter.Add(typeof(SpriteSystem));
        _overlays.AddOverlay(new GizmoHudOverlay(EntityManager, _players, _cache));
        SubscribeLocalEvent<GizmoCaseComponent, AfterAutoHandleStateEvent>(OnCaseState);
        SubscribeLocalEvent<GizmoMedicComponent, AfterAutoHandleStateEvent>(OnSeatState);
        SubscribeLocalEvent<GizmoMedicComponent, ComponentStartup>(OnSeatStart);
        SubscribeLocalEvent<GizmoMedicComponent, ComponentShutdown>(OnSeatShutdown);
        SubscribeLocalEvent<GizmoBoardComponent, ComponentStartup>(OnBoardStartup);
        SubscribeLocalEvent<GizmoBoardComponent, AfterAutoHandleStateEvent>(OnBoardState);
        SubscribeLocalEvent<GizmoDiskComponent, ComponentStartup>(OnDiskStartup);
        SubscribeLocalEvent<GizmoDiskComponent, AfterAutoHandleStateEvent>(OnDiskState);
    }

    private void OnBoardStartup(Entity<GizmoBoardComponent> ent, ref ComponentStartup args)
    {
        RefreshBoard(ent);
    }

    private void OnBoardState(Entity<GizmoBoardComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        RefreshBoard(ent);
    }

    private void OnDiskStartup(Entity<GizmoDiskComponent> ent, ref ComponentStartup args)
    {
        RefreshDisk(ent);
    }

    private void OnDiskState(Entity<GizmoDiskComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        RefreshDisk(ent);
    }

    private void RefreshBoard(Entity<GizmoBoardComponent> ent)
    {
        var state = ent.Comp.Stage switch
        {
            GizmoBoardStage.Drawn => ent.Comp.SpriteState + "-drawn",
            GizmoBoardStage.Soldering => ent.Comp.SpriteState + "-etched",
            GizmoBoardStage.Soldered => ent.Comp.SpriteState + "-soldered",
            GizmoBoardStage.Burnt => ent.Comp.SpriteState + "-burnt",
            _ => ent.Comp.SpriteState,
        };

        SetState(ent, state);
    }

    private void RefreshDisk(Entity<GizmoDiskComponent> ent)
    {
        var state = ent.Comp.Kind switch
        {
            GizmoDiskKind.Antivirus => "disk-antivirus",
            GizmoDiskKind.AntivirusSpider => "disk-antivirus-spider",
            GizmoDiskKind.AntivirusGlitch => "disk-antivirus-glitch",
            GizmoDiskKind.AntivirusAdware => "disk-antivirus-adware",
            GizmoDiskKind.VirusSpider => "disk-virus-spider",
            GizmoDiskKind.VirusGlitch => "disk-virus-glitch",
            GizmoDiskKind.VirusAdware => "disk-virus-adware",
            _ => "disk",
        };

        SetState(ent, state);
    }

    private void SetState(EntityUid uid, string state)
    {
        if (TryComp<SpriteComponent>(uid, out var sprite))
            _sprite.LayerSetRsiState((uid, sprite), 0, state);
    }
}
