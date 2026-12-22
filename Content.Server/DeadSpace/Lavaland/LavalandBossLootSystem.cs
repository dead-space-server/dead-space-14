// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Server.NPC.Components;
using Content.Server.NPC.HTN;
using Content.Server.NPC.Systems;
using Content.Server.Polymorph.Components;
using Content.Server.Polymorph.Systems;
using Content.Server.Station.Systems;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Administration.Logs;
using Content.Shared.Administration.Systems;
using Content.Shared.Body.Systems;
using Content.Shared.Chat;
using Content.Shared.Chemistry.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Lavaland;
using Content.Shared.Examine;
using Content.Shared.Ghost;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Components;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory.Events;
using Content.Shared.Maps;
using Content.Shared.Mind;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Systems;
using Content.Shared.Objectives.Components;
using Content.Shared.Polymorph;
using Content.Shared.Popups;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;
using Content.Shared.Physics;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Spawners;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Lavaland;

/// <summary>
/// Megafauna loot ported from tgstation: mayhem in a bottle, anomalous crystals,
/// the voice of god and the H.E.C.K. suit curse.
/// </summary>
public sealed partial class LavalandBossLootSystem : EntitySystem
{
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private GunSystem _gun = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private ITileDefinitionManager _tiles = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private NPCRetaliationSystem _retaliation = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private PolymorphSystem _polymorph = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private RejuvenateSystem _rejuvenate = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedHumanoidAppearanceSystem _humanoid = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private StationSpawningSystem _spawning = default!;

    /// <summary>How near the fauna after someone must be to go on after the beast they turned into.</summary>
    private const float KeepChaseRange = 20f;

    private const string TargetKey = "Target";

    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();
    private readonly List<EntityUid> _expired = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LavalandMayhemBottleComponent, UseInHandEvent>(OnMayhem);
        SubscribeLocalEvent<LavalandMayhemAffectedComponent, ComponentShutdown>(OnMayhemShutdown);
        SubscribeLocalEvent<LavalandMayhemObjectiveComponent, ObjectiveGetProgressEvent>(OnMayhemProgress);
        SubscribeLocalEvent<LavalandAnomalousCrystalComponent, InteractHandEvent>(OnCrystalTouch);
        SubscribeLocalEvent<LavalandAnomalousCrystalComponent, ExaminedEvent>(OnCrystalExamined);
        SubscribeLocalEvent<LavalandVoiceOfGodItemComponent, UseInHandEvent>(OnVoiceItemUse);
        SubscribeLocalEvent<LavalandShapeshiftBloodComponent, UseInHandEvent>(OnShapeshiftBlood);
        SubscribeLocalEvent<PolymorphableComponent, PolymorphedEvent>(OnPolymorphed);
        SubscribeLocalEvent<LavalandBeastFormComponent, PolymorphedEvent>(OnBeastReverted);
        SubscribeLocalEvent<LavalandBeastFormComponent, MeleeHitEvent>(OnBeastHit);
        SubscribeLocalEvent<LavalandVoiceOfGodComponent, EntitySpokeEvent>(OnVoiceSpoke);
        SubscribeLocalEvent<LavalandCursedWhispersComponent, GotEquippedEvent>(OnCursedEquipped);
        SubscribeLocalEvent<LavalandCursedWhispersComponent, GotUnequippedEvent>(OnCursedUnequipped);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var now = _timing.CurTime;

        _expired.Clear();
        var mayhem = EntityQueryEnumerator<LavalandMayhemAffectedComponent>();
        while (mayhem.MoveNext(out var uid, out var affected))
        {
            if (now >= affected.EndsAt)
                _expired.Add(uid);
        }
        foreach (var uid in _expired)
            EndMayhem(uid);

        var crystals = EntityQueryEnumerator<LavalandAnomalousCrystalComponent>();
        while (crystals.MoveNext(out var uid, out var crystal))
        {
            if (crystal.FireAt is not { } fireAt || now < fireAt)
                continue;

            crystal.FireAt = null;
            _appearance.SetData(uid, Shared.DeadSpace.Lavaland.LavalandArtifactVisuals.Active, false);
            TriggerCrystal((uid, crystal));
        }

        var cursed = EntityQueryEnumerator<LavalandCursedWhispersComponent>();
        while (cursed.MoveNext(out _, out var curse))
        {
            if (curse.Wearer is not { } wearer || now < curse.NextWhisper || curse.Messages.Count == 0)
                continue;

            curse.NextWhisper = now + RandomInterval(curse);
            _popup.PopupEntity(Loc.GetString(_random.Pick(curse.Messages)), wearer, wearer, PopupType.SmallCaution);
        }
    }

    #region Mayhem

    private void OnMayhem(Entity<LavalandMayhemBottleComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;
        args.Handled = true;

        var user = args.User;
        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(user):user} shattered a bottle of mayhem");
        if (ent.Comp.Sound != null)
            _audio.PlayPvs(ent.Comp.Sound, user);

        var coordinates = Transform(user).Coordinates;
        QueueDel(ent);

        _mobs.Clear();
        _lookup.GetEntitiesInRange(coordinates, ent.Comp.Range, _mobs);
        foreach (var mob in _mobs)
        {
            if (!HasComp<HumanoidAppearanceComponent>(mob) || _mobState.IsDead(mob, mob.Comp) ||
                HasComp<LavalandMayhemAffectedComponent>(mob))
            {
                continue;
            }

            StartMayhem(mob, ent.Comp);
        }
    }

    private void StartMayhem(EntityUid target, LavalandMayhemBottleComponent bottle)
    {
        foreach (var held in _hands.EnumerateHeld(target).ToList())
            _hands.TryDrop(target, held, checkActionBlocker: false);

        var weapon = Spawn(bottle.Weapon, Transform(target).Coordinates);
        EnsureComp<UnremoveableComponent>(weapon);
        // It goes on its own too: a gibbed berserker drops it, and nothing would ever take it away then.
        EnsureComp<TimedDespawnComponent>(weapon).Lifetime = (float) bottle.Duration.TotalSeconds;
        _hands.PickupOrDrop(target, weapon);

        _rejuvenate.PerformRejuvenate(target);
        if (bottle.Reagent is { } reagent)
            _bloodstream.TryAddToBloodstream(target, new Solution(reagent, bottle.ReagentAmount));

        var affected = EnsureComp<LavalandMayhemAffectedComponent>(target);
        affected.Weapon = weapon;
        affected.EndsAt = _timing.CurTime + bottle.Duration;
        EnsureComp<LavalandMayhemVisionComponent>(target);
        if (_mind.TryGetMind(target, out var mindId, out var mind) && _mind.TryAddObjective(mindId, mind, bottle.Objective))
            affected.Mind = mindId;
        _popup.PopupEntity(Loc.GetString("lavaland-mayhem-start"), target, target, PopupType.LargeCaution);
        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(target):target} entered a mayhem frenzy");
    }

    private void EndMayhem(EntityUid target)
    {
        RemComp<LavalandMayhemAffectedComponent>(target);
        _popup.PopupEntity(Loc.GetString("lavaland-mayhem-end"), target, target);
    }

    /// <summary>The frenzy is over, whatever ended it (time, death, the body gone): the weapon goes with it.</summary>
    private void OnMayhemShutdown(Entity<LavalandMayhemAffectedComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Weapon is { } weapon && !TerminatingOrDeleted(weapon))
            QueueDel(weapon);

        if (!TerminatingOrDeleted(ent))
            RemComp<LavalandMayhemVisionComponent>(ent);
        if (!TryComp<MindComponent>(ent.Comp.Mind, out var mind))
            return;

        var index = mind.Objectives.FindIndex(HasComp<LavalandMayhemObjectiveComponent>);
        _mind.TryRemoveObjective(ent.Comp.Mind.Value, mind, index);
    }

    private void OnMayhemProgress(Entity<LavalandMayhemObjectiveComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = 1f;
    }

    #endregion

    #region Anomalous crystals

    private void OnCrystalExamined(Entity<LavalandAnomalousCrystalComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.ObserverDescription is { } description && HasComp<GhostComponent>(args.Examiner))
            args.PushMarkup(Loc.GetString(description));
    }

    private void OnCrystalTouch(Entity<LavalandAnomalousCrystalComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;
        args.Handled = true;

        var now = _timing.CurTime;
        if (now < ent.Comp.NextUse || ent.Comp.FireAt != null)
            return;

        ent.Comp.NextUse = now + ent.Comp.ChargeTime + ent.Comp.Cooldown;
        ent.Comp.FireAt = now + ent.Comp.ChargeTime;
        ent.Comp.Activator = args.User;
        _appearance.SetData(ent, Shared.DeadSpace.Lavaland.LavalandArtifactVisuals.Active, true);
        if (ent.Comp.Sound != null)
            _audio.PlayPvs(ent.Comp.Sound, ent);
    }

    private void TriggerCrystal(Entity<LavalandAnomalousCrystalComponent> ent)
    {
        switch (ent.Comp.Effect)
        {
            case LavalandCrystalEffect.Emitter:
                FireCrystal(ent);
                break;
            case LavalandCrystalEffect.Revive:
                ReviveAround(ent);
                break;
            case LavalandCrystalEffect.ThemeWarp:
                WarpTheme(ent);
                break;
        }
    }

    private void FireCrystal(Entity<LavalandAnomalousCrystalComponent> ent)
    {
        if (ent.Comp.Projectiles.Count == 0)
            return;

        var origin = _transform.GetWorldPosition(ent);
        var direction = ent.Comp.Activator is { } activator && Exists(activator)
            ? origin - _transform.GetWorldPosition(activator)
            : _random.NextAngle().ToVec();
        if (direction.LengthSquared() < 0.01f)
            direction = _random.NextAngle().ToVec();

        var projectile = Spawn(_random.Pick(ent.Comp.Projectiles), Transform(ent).Coordinates);
        _gun.ShootProjectile(projectile, Vector2.Normalize(direction), Vector2.Zero, ent, ent, ent.Comp.ProjectileSpeed);
    }

    private void ReviveAround(Entity<LavalandAnomalousCrystalComponent> ent)
    {
        _mobs.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.Range, _mobs);
        foreach (var mob in _mobs)
        {
            if (!HasComp<HumanoidAppearanceComponent>(mob) || !_mobState.IsDead(mob, mob.Comp))
                continue;

            if (ent.Comp.ReviveSpecies is { } species)
                _humanoid.SetSpecies(mob, species);
            _rejuvenate.PerformRejuvenate(mob);
            if (ent.Comp.ReviveGear is { } gear)
                _spawning.EquipStartingGear(mob, gear);
            _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent.Owner):crystal} revived {ToPrettyString(mob):target}");
        }
    }

    private void WarpTheme(Entity<LavalandAnomalousCrystalComponent> ent)
    {
        var xform = Transform(ent);
        if (ent.Comp.ThemeTiles.Count == 0 || xform.GridUid is not { } gridUid ||
            !TryComp<MapGridComponent>(gridUid, out var grid))
        {
            return;
        }

        var tileDef = (ContentTileDefinition) _tiles[_random.Pick(ent.Comp.ThemeTiles)];
        var center = _map.TileIndicesFor(gridUid, grid, xform.Coordinates);
        var radius = (int) MathF.Ceiling(ent.Comp.Range);
        for (var x = -radius; x <= radius; x++)
        {
            for (var y = -radius; y <= radius; y++)
            {
                if (x * x + y * y > ent.Comp.Range * ent.Comp.Range)
                    continue;

                var indices = center + new Vector2i(x, y);
                if (!_map.TryGetTileRef(gridUid, grid, indices, out var tileRef) || tileRef.Tile.IsEmpty)
                    continue;

                _map.SetTile(gridUid, grid, indices, new Tile(tileDef.TileId));
            }
        }
    }

    #endregion

    #region Voice of god

    private void OnShapeshiftBlood(Entity<LavalandShapeshiftBloodComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || !HasComp<HumanoidAppearanceComponent>(args.User))
            return;
        args.Handled = true;

        var polymorphable = EnsureComp<PolymorphableComponent>(args.User);
        var known = polymorphable.PolymorphActions;
        if (known != null && known.ContainsKey(ent.Comp.Polymorph))
        {
            _popup.PopupEntity(Loc.GetString("lavaland-wendigo-blood-known"), args.User, args.User);
            return;
        }

        _polymorph.CreatePolymorphAction(ent.Comp.Polymorph, (args.User, polymorphable));
        if (polymorphable.PolymorphActions is { } actions && actions.TryGetValue(ent.Comp.Polymorph, out var action))
            RemComp<ConfirmableActionComponent>(action);
        _audio.PlayPvs(ent.Comp.Sound, args.User);
        _popup.PopupEntity(Loc.GetString("lavaland-wendigo-blood-drunk"), args.User, args.User, PopupType.Large);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.User):user} gained a beast form from {ToPrettyString(ent):item}");
        QueueDel(ent);
    }

    /// <summary>
    /// The polymorph cooldown starts when the beast turns back, but the action itself never learns of it: show it there.
    /// </summary>
    private void OnBeastReverted(Entity<LavalandBeastFormComponent> ent, ref PolymorphedEvent args)
    {
        if (!args.IsRevert ||
            !TryComp<PolymorphedEntityComponent>(ent, out var form) ||
            !TryComp<PolymorphableComponent>(args.NewEntity, out var polymorphable) ||
            polymorphable.PolymorphActions is not { } actions)
            return;

        var cooldown = form.Configuration.Cooldown;
        if (cooldown <= TimeSpan.Zero)
            return;

        foreach (var (id, action) in actions)
        {
            if (_proto.Resolve(id, out var polymorph) && polymorph.Configuration.Entity == form.Configuration.Entity)
                _actions.SetCooldown(action, cooldown);
        }
    }

    private void OnPolymorphed(Entity<PolymorphableComponent> ent, ref PolymorphedEvent args)
    {
        var beast = args.NewEntity;
        if (args.IsRevert || !HasComp<LavalandBeastFormComponent>(beast))
            return;

        if (TryComp<PolymorphedEntityComponent>(beast, out var form) && form.Action is { } revert)
            RemComp<ConfirmableActionComponent>(revert);

        // The old body is already off the map: distances are measured from the beast.
        var coordinates = Transform(beast).Coordinates;
        var query = EntityQueryEnumerator<HTNComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var htn, out var xform))
        {
            if (htn.Blackboard.TryGetValue<EntityUid>(TargetKey, out var target, EntityManager) &&
                target == args.OldEntity && _transform.InRange(xform.Coordinates, coordinates, KeepChaseRange))
            {
                SetOn(uid, beast);
            }
        }
    }

    private void OnBeastHit(Entity<LavalandBeastFormComponent> ent, ref MeleeHitEvent args)
    {
        foreach (var hit in args.HitEntities)
        {
            // Someone's pet does not turn on a friend.
            if (hit != ent.Owner && HasComp<HTNComponent>(hit) && !HasComp<LavalandTamedComponent>(hit))
                SetOn(hit, ent);
        }
    }

    private void SetOn(EntityUid npc, EntityUid target)
    {
        // Those with a memory for offences forget in their own time.
        if (TryComp<NPCRetaliationComponent>(npc, out var retaliation))
            _retaliation.TryRetaliate((npc, retaliation), target);
        else
            _faction.AggroEntity(npc, target);
    }

    private void OnVoiceItemUse(Entity<LavalandVoiceOfGodItemComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;
        args.Handled = true;

        var voice = EnsureComp<LavalandVoiceOfGodComponent>(args.User);
        voice.Commands = new List<LavalandVoiceCommand>(ent.Comp.Commands);
        voice.Range = ent.Comp.Range;
        voice.Sound = ent.Comp.Sound;
        _popup.PopupEntity(Loc.GetString("lavaland-voice-of-god-gained"), args.User, args.User, PopupType.Large);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.User):user} gained the voice of god");
        QueueDel(ent);
    }

    private void OnVoiceSpoke(Entity<LavalandVoiceOfGodComponent> ent, ref EntitySpokeEvent args)
    {
        var now = _timing.CurTime;
        if (args.ObfuscatedMessage != null)
            return;

        // What was said, before any accent mangled it: a unathi hissing an order still gives it.
        var message = (string.IsNullOrEmpty(args.OriginalMessage) ? args.Message : args.OriginalMessage).ToLowerInvariant();
        LavalandVoiceCommand? command = null;
        foreach (var candidate in ent.Comp.Commands)
        {
            if (candidate.Words.Any(word => ContainsWord(message, word)))
            {
                command = candidate;
                break;
            }
        }

        if (command == null)
            return;

        // An order given too soon: the speaker learns how long the voice still needs.
        if (now < ent.Comp.NextCommand)
        {
            var left = (int) Math.Ceiling((ent.Comp.NextCommand - now).TotalSeconds);
            _popup.PopupEntity(Loc.GetString("lavaland-voice-of-god-cooldown", ("seconds", left)), ent.Owner, ent.Owner);
            return;
        }

        ent.Comp.NextCommand = now + command.Cooldown;
        if (ent.Comp.Sound != null)
            _audio.PlayPvs(ent.Comp.Sound, ent);

        var origin = _transform.GetWorldPosition(ent);
        _mobs.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.Range, _mobs);
        foreach (var mob in _mobs)
        {
            // The voice does not carry through walls.
            if (mob.Owner == ent.Owner || _mobState.IsDead(mob, mob.Comp) ||
                !_interaction.InRangeUnobstructed(ent.Owner, mob.Owner, ent.Comp.Range + 1f))
            {
                continue;
            }

            // Frozen on the spot, still standing: knocking down is the kneel command's job. Whatever they hold
            // stays in their hands either way.
            if (command.Stun > TimeSpan.Zero)
                _stun.TryUpdateStunDuration(mob.Owner, command.Stun, drop: false);
            if (command.Knockdown > TimeSpan.Zero)
                _stun.TryKnockdown(mob.Owner, command.Knockdown, drop: false);
            if (command.Damage is { } damage)
                _damageable.TryChangeDamage(mob.Owner, damage, true, origin: ent);
            // Thrown like the clown's push horn does it: fast, and with the floor's friction made up for, so they
            // really land RepelDistance away - a slow throw was eaten by a mob's own friction within a tile or two.
            if (command.Repel > 0f && command.RepelDistance > 0f)
            {
                var away = _transform.GetWorldPosition(mob) - origin;
                if (away.LengthSquared() > 0.01f)
                {
                    // Only as far as the first wall behind them: this fast a throw went straight through thin rock.
                    var direction = Vector2.Normalize(away);
                    var distance = FreeDistance(mob.Owner, direction, command.RepelDistance);
                    if (distance > 0.1f)
                    {
                        _throwing.TryThrow(mob.Owner, direction * distance, command.Repel, ent.Owner,
                            pushbackRatio: 0f, compensateFriction: true, recoil: false, doSpin: false);
                    }
                }
            }
        }

        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent.Owner):user} used the voice of god: {args.Message}");
    }

    /// <summary>How far (tiles) the mob can fly this way before something solid, short of it by half a tile.</summary>
    private float FreeDistance(EntityUid mob, Vector2 direction, float wanted)
    {
        var position = _transform.GetMapCoordinates(mob);
        var ray = new CollisionRay(position.Position, direction, (int) CollisionGroup.Impassable);
        foreach (var hit in _physics.IntersectRay(position.MapId, ray, wanted, mob, returnOnFirstHit: false))
        {
            if (hit.HitEntity == mob || HasComp<MobStateComponent>(hit.HitEntity))
                continue;

            return MathF.Max(0f, hit.Distance - 0.5f);
        }

        return wanted;
    }

    /// <summary>
    /// The word on its own, not inside another one: "гори" must not go off on "горит".
    /// </summary>
    private static bool ContainsWord(string message, string word)
    {
        var start = 0;
        while ((start = message.IndexOf(word, start, StringComparison.Ordinal)) >= 0)
        {
            var end = start + word.Length;
            if ((start == 0 || !char.IsLetterOrDigit(message[start - 1])) &&
                (end == message.Length || !char.IsLetterOrDigit(message[end])))
            {
                return true;
            }

            start++;
        }

        return false;
    }

    #endregion

    #region H.E.C.K. suit

    private void OnCursedEquipped(Entity<LavalandCursedWhispersComponent> ent, ref GotEquippedEvent args)
    {
        ent.Comp.Wearer = args.Equipee;
        ent.Comp.NextWhisper = _timing.CurTime + RandomInterval(ent.Comp);
    }

    private void OnCursedUnequipped(Entity<LavalandCursedWhispersComponent> ent, ref GotUnequippedEvent args)
    {
        if (ent.Comp.Wearer == args.Equipee)
            ent.Comp.Wearer = null;
    }

    private TimeSpan RandomInterval(LavalandCursedWhispersComponent curse)
    {
        var min = curse.MinInterval.TotalSeconds;
        var max = Math.Max(min, curse.MaxInterval.TotalSeconds);
        return TimeSpan.FromSeconds(_random.NextDouble(min, max));
    }

    #endregion
}
