// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.Linq;
using System.Numerics;
using Content.Server.Atmos.EntitySystems;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Shared.Administration.Systems;
using Content.Shared.Charges.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.CombatMode;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Weapons.Melee;
using Content.Shared.Charges.Systems;
using Content.Shared.Mind;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Containers;
using Content.Server.Destructible;
using Content.Server.Emp;
using Content.Server.Explosion.EntitySystems;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Lightning;
using Content.Server.Lightning.Components;
using Content.Server.Magic;
using Content.Server.NPC.HTN;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Prototypes;
using Content.Server.Polymorph.Systems;
using Content.Server.Spawners.Components;
using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.Actions.Components;
using Content.Shared.Alert;
using Content.Shared.Chat;
using Content.Shared.Magic.Events;
using Content.Shared.Damage.Systems;
using Content.Shared.Destructible.Thresholds.Triggers;
using Content.Shared.Explosion;
using Content.Shared.Explosion.Components;
using Content.Shared.DeadSpace.Wizard.Runes;
using Content.Shared.Ghost;
using Content.Shared.Gibbing;
using Content.Shared.Hands.Components;
using Content.Shared.Interaction.Components;
using Content.Shared.Item;
using Content.Shared.Magic.Components;
using Content.Shared.Maps;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Physics;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Polymorph;
using Content.Shared.Popups;
using Content.Shared.Projectiles;
using Content.Shared.RepulseAttract.Events;
using Content.Shared.Stunnable;
using Content.Shared.Tag;
using Content.Shared.Trigger.Components.Triggers;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Serialization.Markdown.Value;
using Robust.Shared.Spawners;

namespace Content.Server.DeadSpace.Wizard.Runes;

public sealed class RuneCastContext
{
    public readonly EntityUid Caster;
    public readonly EntityCoordinates Point;
    public readonly EntityUid? Target;
    public readonly float Power;
    public readonly int Extra;
    public readonly float RangeScale;
    public readonly float DurationScale;
    public readonly float DamageScale;
    public bool KeepUltimateReady;
    public readonly RuneEffectTarget AutoTarget;
    public readonly RuneSpawnPattern AutoPattern;
    public readonly string? Element;
    public readonly RuneComposition? Composition;
    public readonly float PowerScale;
    public readonly Dictionary<EntityUid, float> Touched = new();
    public readonly Dictionary<EntityUid, RuneMark> MarksBefore = new();
    public readonly HashSet<EntityUid> FreshlyDisplaced = new();
    public RuneActiveSpell? Active;

    public RuneCastContext(EntityUid caster, EntityCoordinates point, EntityUid? target, RuneComposition? composition,
        float powerScale = 1f, float durationScale = 1f)
    {
        Composition = composition;
        PowerScale = powerScale;
        AutoTarget = composition?.Form.AutoTarget ?? RuneEffectTarget.AroundCaster;
        AutoPattern = composition?.Form.AutoPattern ?? RuneSpawnPattern.AtCaster;
        Element = composition?.Element.ID;
        Caster = caster;
        Point = point;
        Target = target;
        Power = (composition?.Power ?? 1f) * powerScale;
        Extra = composition?.Extra ?? 0;
        RangeScale = composition?.RangeScale ?? 1f;
        DurationScale = (composition?.DurationScale ?? 1f) * durationScale;
        DamageScale = composition?.Spell?.DamageScale ?? 1f;
    }
}

[RegisterComponent]
public sealed partial class RuneTimedComponentsComponent : Component
{
    public readonly List<RuneTimedEntry> Entries = new();
}

public sealed class RuneTimedEntry
{
    public readonly List<string> Added;
    public readonly TimeSpan End;
    public readonly ProtoId<AlertPrototype>? Alert;
    public readonly string? Group;

    public RuneTimedEntry(List<string> added, TimeSpan end, ProtoId<AlertPrototype>? alert, string? group)
    {
        Added = added;
        End = end;
        Alert = alert;
        Group = group;
    }
}

[RegisterComponent]
public sealed partial class RuneBlastWardComponent : Component
{
    public TimeSpan End;
}

[RegisterComponent]
public sealed partial class RuneMorphDropComponent : Component
{
}

[RegisterComponent]
public sealed partial class RuneHostileComponent : Component
{
    public HashSet<ProtoId<NpcFactionPrototype>> Factions = new();

    public TimeSpan End;

    public TimeSpan NextSwing;

    public bool Combat;
}

[RegisterComponent]
public sealed partial class RuneScaledBlastComponent : Component
{
    public EntProtoId Prototype;

    public float Power = 1f;

    public EntityUid? Caster;
}

[RegisterComponent]
public sealed partial class RuneTossedComponent : Component
{
    public float Speed = 8f;

    public float Interval = 0.5f;

    public TimeSpan End;

    public TimeSpan Next;
}

[RegisterComponent]
public sealed partial class RuneImmortalityComponent : Component
{
    public TimeSpan End;

    public bool Granted;
}

public sealed partial class RuneCasterSystem
{
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private GunSystem _gun = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private MovementModStatusSystem _movementMod = default!;
    [Dependency] private FlammableSystem _flammable = default!;
    [Dependency] private PolymorphSystem _polymorph = default!;
    [Dependency] private GibbingSystem _gibbing = default!;
    [Dependency] private MagicSystem _magic = default!;
    [Dependency] private LightningSystem _lightning = default!;
    [Dependency] private EmpSystem _emp = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private SharedHumanoidAppearanceSystem _humanoid = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private SharedChargesSystem _charges = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private RejuvenateSystem _rejuvenate = default!;
    [Dependency] private SharedGodmodeSystem _godmode = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private SharedItemSystem _item = default!;
    [Dependency] private ISerializationManager _serialization = default!;
    [Dependency] private SharedMeleeWeaponSystem _melee = default!;
    [Dependency] private SharedCombatModeSystem _combatMode = default!;
    [Dependency] private ExplosionSystem _explosion = default!;

    private const float ProjectileReach = 12f;
    private const float HostileSwingInterval = 0.5f;
    private const float AnimateHealthScale = 0.06f;
    private const float BlastWardTail = 3f;
    private const float AnimateNormalWeight = 4f;
    private const float AnimateMinSize = 0.35f;
    private const float AnimateLargeSize = 2.5f;
    private const float SwarmWeakness = 0.6f;
    private static readonly ProtoId<AlertPrototype> ImmortalAlert = "RuneAlertImmortal";
    private EntityUid? _lightningOwner;

    private static readonly EntProtoId SlowStatus = "RuneSlowStatusEffect";
    private static readonly EntProtoId FeralEye = "RuneFeralEye";
    private static readonly ProtoId<NpcFactionPrototype> FeralFaction = "AllHostile";
    private const string FeralCompound = "SimpleHostileCompound";
    private static readonly ProtoId<TagPrototype> AnimateBlacklistTag = "AnimateSpellBlacklist";

    private static readonly string[] AnimateBlacklist =
    {
        "NukeDisk",
        "GravityGenerator",
        "AnomalyGenerator",
        "TegGenerator",
        "TegCirculator",
        "XenoArtifact",
    };

    private static readonly EntProtoId AnimateAction = "ActionAnimateSpell";
    private static readonly ProtoId<TagPrototype> WandTag = "WizardWand";

    private void InitializeEffects()
    {
        SubscribeLocalEvent<LightningComponent, ComponentInit>(OnWizardLightningInit);
        SubscribeLocalEvent<RuneBlastWardComponent, GetExplosionResistanceEvent>(OnBlastWard);
        SubscribeLocalEvent<RuneMorphDropComponent, PolymorphedEvent>(OnMorphReverted);
        SubscribeLocalEvent<RuneScaledBlastComponent, TimedDespawnEvent>(OnScaledBlast);
    }

    private void OnScaledBlast(Entity<RuneScaledBlastComponent> ent, ref TimedDespawnEvent args)
    {
        var blast = EntityManager.CreateEntityUninitialized(ent.Comp.Prototype, Transform(ent).Coordinates);
        var explosive = CompOrNull<ExplosiveComponent>(blast);
        if (explosive != null)
            RemComp<TriggerOnSpawnComponent>(blast);

        EntityManager.InitializeAndStartEntity(blast);
        if (explosive != null)
            _explosion.TriggerExplosive(blast, explosive, totalIntensity: explosive.TotalIntensity * ent.Comp.Power, user: ent.Comp.Caster);
    }

    private void OnMorphReverted(Entity<RuneMorphDropComponent> ent, ref PolymorphedEvent args)
    {
        if (!args.IsRevert)
            return;

        var coords = Transform(ent).Coordinates;
        var worn = new List<EntityUid>();
        if (_inventory.TryGetContainerSlotEnumerator(ent.Owner, out var slots))
        {
            var names = new List<string>();
            while (slots.MoveNext(out var slot))
            {
                if (slot.ContainedEntity is { } item)
                {
                    names.Add(slot.ID);
                    worn.Add(item);
                }
            }

            foreach (var name in names)
                _inventory.TryUnequip(ent.Owner, name, true, true);
        }

        foreach (var held in _hands.EnumerateHeld(ent.Owner).ToList())
        {
            worn.Add(held);
            _hands.TryDrop(ent.Owner, held, coords, checkActionBlocker: false);
        }

        foreach (var item in worn)
        {
            if (TerminatingOrDeleted(item))
                continue;

            _container.TryRemoveFromContainer(item, true);
            _transform.SetCoordinates(item, coords);
            _transform.AttachToGridOrMap(item);
        }
    }

    private void OnBlastWard(Entity<RuneBlastWardComponent> ent, ref GetExplosionResistanceEvent args)
    {
        if (Timing.CurTime < ent.Comp.End)
            args.DamageCoefficient = 0f;
    }

    private void UpdateBlastWards()
    {
        var query = EntityQueryEnumerator<RuneBlastWardComponent>();
        while (query.MoveNext(out var uid, out var ward))
        {
            if (Timing.CurTime >= ward.End)
                RemCompDeferred<RuneBlastWardComponent>(uid);
        }
    }

    private void OnWizardLightningInit(EntityUid uid, LightningComponent component, ComponentInit args)
    {
        if (_lightningOwner is not { } owner)
            return;

        EnsureComp<PreventCollideComponent>(uid).Uid = owner;
        if (_scope != null)
            TagSource(uid, _scope);
    }

    private void Apply(RuneCastContext ctx, RuneSpellEffect effect)
    {
        var outer = _scope;
        _scope = ctx;
        try
        {
            ApplyEffect(ctx, effect);
        }
        finally
        {
            _scope = outer;
        }
    }

    private void ApplyEffect(RuneCastContext ctx, RuneSpellEffect effect)
    {
        switch (effect)
        {
            case RuneProjectileEffect projectile:
                ApplyProjectile(ctx, projectile);
                break;
            case RuneSpawnEffect spawn:
                ApplySpawn(ctx, spawn);
                break;
            case RuneSpawnRandomEffect spawnRandom:
                ApplySpawnRandom(ctx, spawnRandom);
                break;
            case RuneDamageEffect damage:
                ApplyDamage(ctx, damage);
                break;
            case RuneStaminaEffect stamina:
                foreach (var target in Targets(ctx, stamina))
                    _stamina.TakeStaminaDamage(target, StaminaAmount(ctx, target, stamina), source: ctx.Caster, ignoreResist: stamina.ResistAs != null);
                break;
            case RuneKnockdownEffect knockdown:
                foreach (var target in Targets(ctx, knockdown))
                    _stun.TryKnockdown(target, TimeSpan.FromSeconds(knockdown.Time * ctx.DurationScale * (knockdown.PowerScales ? ctx.Power : 1f)));
                break;
            case RuneTemperatureEffect temperature:
                ApplyTemperature(ctx, temperature);
                break;
            case RuneInjectEffect inject:
                ApplyInject(ctx, inject);
                break;
            case RuneBloodEffect blood:
                ApplyBlood(ctx, blood);
                break;
            case RuneDisarmEffect disarm:
                ApplyDisarm(ctx, disarm);
                break;
            case RuneEmoteEffect emote:
                ApplyEmote(ctx, emote);
                break;
            case RuneDefibEffect defib:
                ApplyDefib(ctx, defib);
                break;
            case RuneLightningStrikeEffect strike:
                ApplyLightningStrike(ctx, strike);
                break;
            case RuneSoakEffect soak:
                ApplySoak(ctx, soak);
                break;
            case RuneVacuumEffect vacuum:
                ApplyVacuum(ctx, vacuum);
                break;
            case RuneSlowEffect slow:
                foreach (var target in Targets(ctx, slow))
                {
                    var status = slow.Status ?? SlowStatus;
                    _movementMod.TryUpdateMovementSpeedModDuration(target, status, TimeSpan.FromSeconds(slow.Time * ctx.DurationScale), slow.Multiplier);
                    if (slow.Status != null)
                        TrackStatus(ctx, target, status);
                }
                break;
            case RuneCauterizeEffect cauterize:
                foreach (var target in Targets(ctx, cauterize))
                    Cauterize(target);
                break;
            case RuneIgniteEffect ignite:
                foreach (var target in Targets(ctx, ignite))
                    _flammable.AdjustFireStacks(target, ignite.FireStacks * ctx.Power * Touch(ctx, target), ignite: true);
                break;
            case RuneExtinguishEffect extinguish:
                foreach (var target in Targets(ctx, extinguish))
                    _flammable.Extinguish(target);
                break;
            case RunePushEffect push:
                ApplyPush(ctx, push);
                break;
            case RuneTeleportEffect teleport:
                ApplyTeleport(ctx, teleport);
                break;
            case RunePolymorphEffect polymorph:
                foreach (var target in Targets(ctx, polymorph))
                    ApplyPolymorph(ctx, target, polymorph);
                break;
            case RuneComponentsEffect components:
                foreach (var target in Targets(ctx, components))
                    ApplyComponents(target, components, ctx.DurationScale, ctx.Power, GroupOf(ctx, target));
                break;
            case RuneParalyzeEffect paralyze:
                foreach (var target in Targets(ctx, paralyze))
                    _stun.TryUpdateParalyzeDuration(target, TimeSpan.FromSeconds(paralyze.Time * ctx.DurationScale * (paralyze.PowerScales ? ctx.Power : 1f)));
                break;
            case RuneOrbitShieldEffect shield:
                ApplyOrbitShield(ctx, shield);
                break;
            case RuneRegenerationEffect regeneration:
                foreach (var target in Targets(ctx, regeneration))
                {
                    StartRegeneration(target, new RuneRegenerationEntry(
                        regeneration.PerSecond * ctx.Power,
                        Timing.CurTime + TimeSpan.FromSeconds(regeneration.Duration * ctx.DurationScale),
                        regeneration.Alert,
                        regeneration.HealPerSecond * ctx.Power,
                        regeneration.OrganMendPerSecond * ctx.Power,
                        GroupOf(ctx, target)));
                }
                break;
            case RuneStatusEffect status:
                foreach (var target in Targets(ctx, status))
                {
                    _status.TryAddStatusEffectDuration(target, status.Status, TimeSpan.FromSeconds(status.Time * ctx.DurationScale));
                    TrackStatus(ctx, target, status.Status);
                }
                break;
            case RuneTelekinesisEffect telekinesis:
                ApplyTelekinesis(ctx, telekinesis);
                break;
            case RuneRecallEffect:
                ApplyRecall(ctx);
                break;
            case RuneMirrorCrowdEffect mirror:
                ApplyMirrorCrowd(ctx, mirror);
                break;
            case RuneChargeEffect charge:
                ApplyCharge(ctx, charge);
                break;
            case RuneMindSwapEffect swap:
                ApplyMindSwap(ctx, swap);
                break;
            case RuneDecayEffect decay:
                ApplyDecay(ctx, decay);
                break;
            case RuneBarrageEffect barrage:
                ApplyBarrage(ctx, barrage);
                break;
            case RuneReviveEffect revive:
                foreach (var target in Targets(ctx, revive))
                {
                    RestoreFully(target);
                    GrantImmortality(target, revive.Immortality * ctx.DurationScale);
                }
                break;
            case RuneTimeStopEffect timeStop:
                StartTimeStop(ctx, timeStop);
                break;
            case RuneEtherFloorEffect floor:
                GrantEtherFloor(ctx.Caster, floor.Duration * ctx.DurationScale);
                break;
            case RunePortalEffect portal:
                ApplyPortal(ctx, portal);
                break;
            case RuneArenaEffect arena:
                StartArena(ctx, arena);
                break;
            case RuneAnimateEffect animate:
                ApplyAnimate(ctx, animate);
                break;
            case RuneKnockEffect knock:
                _magic.Knock(ctx.Caster, knock.Range * ctx.RangeScale);
                break;
            case RuneGibEffect gib:
                ApplyGib(ctx, gib);
                break;
            case RuneAgeEffect age:
                ApplyAge(ctx, age);
                break;
            case RuneHostileEffect hostile:
                ApplyHostile(ctx, hostile);
                break;
            case RuneMayhemEffect mayhem:
                ApplyMayhem(ctx, mayhem);
                break;
            case RuneLightningEffect lightning:
                ApplyLightning(ctx, lightning);
                break;
            case RuneEmpEffect emp:
                var at = AtPoint(ctx, emp.AtPoint, emp.Auto) ? _transform.ToMapCoordinates(ctx.Point) : _transform.GetMapCoordinates(ctx.Caster);
                _emp.EmpPulse(at, emp.Range * ctx.RangeScale * MathF.Sqrt(ctx.Power), emp.Energy * ctx.Power, TimeSpan.FromSeconds(emp.Duration * ctx.DurationScale), ctx.Caster);
                break;
            case RuneSpeakEffect speak:
                ApplySpeak(ctx, speak);
                break;
            case RuneRandomEffect random when random.Options.Count > 0:
                ApplyEffect(ctx, _random.Pick(random.Options));
                break;
            case RuneScreenFlashEffect flash:
                ApplyScreenFlash(ctx, flash);
                break;
            case RuneLastWordsEffect lastWords:
                ApplyLastWords(ctx, lastWords);
                break;
            case RunePetrifyEffect petrify:
                foreach (var target in Targets(ctx, petrify))
                    Petrify(target, petrify.Color, petrify.Description);
                break;
            case RuneVanishEffect vanish:
                ApplyVanish(ctx, vanish);
                break;
            case RuneRotEffect rot:
                ApplyRot(ctx, rot);
                break;
            case RuneDanceEffect dance:
                ApplyDance(ctx, dance);
                break;
            case RuneThirstEffect thirst:
                ApplyThirst(ctx, thirst);
                break;
            case RuneSnowballEffect snow:
                ApplySnowballs(ctx, snow);
                break;
            case RuneTossEffect toss:
                ApplyToss(ctx, toss);
                break;
        }
    }

    private void ApplyThirst(RuneCastContext ctx, RuneThirstEffect effect)
    {
        foreach (var target in Targets(ctx, effect))
        {
            if (!TryComp<SatiationComponent>(target, out var satiation))
                continue;

            _satiation.ModifyValue((target, satiation), SatiationSystem.Thirst, effect.Amount);
            _popup.PopupEntity(Loc.GetString(effect.Popup), target, target, PopupType.MediumCaution);
        }
    }

    private void ApplySnowballs(RuneCastContext ctx, RuneSnowballEffect effect)
    {
        var count = Math.Max(1, effect.Count + ctx.Extra);
        var damage = effect.Damage * ctx.Power * ctx.DamageScale;
        foreach (var target in Targets(ctx, effect))
        {
            var at = _transform.GetMapCoordinates(target);
            for (var i = 0; i < count; i++)
            {
                var origin = new MapCoordinates(at.Position + _random.NextVector2(0.4f, 1.6f) + new Vector2(0f, 2.4f), at.MapId);
                var ent = Spawn(effect.Prototype, _transform.ToCoordinates(origin));
                if (TryComp<ProjectileComponent>(ent, out var projectile))
                {
                    projectile.Damage *= damage;
                    Dirty(ent, projectile);
                }

                var shot = at.Position - origin.Position;
                _gun.ShootProjectile(ent, shot, Vector2.Zero, ctx.Caster, ctx.Caster, 12f);
            }
        }
    }

    private void ApplyToss(RuneCastContext ctx, RuneTossEffect effect)
    {
        foreach (var target in Targets(ctx, effect))
        {
            var toss = EnsureComp<RuneTossedComponent>(target);
            toss.Speed = effect.Speed;
            toss.Interval = effect.Interval;
            toss.End = Timing.CurTime + TimeSpan.FromSeconds(effect.Duration);
            toss.Next = Timing.CurTime;
        }
    }

    private void UpdateToss()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<RuneTossedComponent>();
        while (query.MoveNext(out var uid, out var toss))
        {
            if (now >= toss.End || TerminatingOrDeleted(uid))
            {
                RemCompDeferred<RuneTossedComponent>(uid);
                continue;
            }

            if (now < toss.Next)
                continue;

            toss.Next = now + TimeSpan.FromSeconds(toss.Interval);
            _throwing.TryThrow(uid, _random.NextVector2(1f, 1f), toss.Speed, uid, recoil: false, compensateFriction: true);
        }
    }

    private void ApplyGib(RuneCastContext ctx, RuneGibEffect effect)
    {
        var feeds = effect.HealPerCorpse > 0f || effect.BloodPerCorpse > 0f;
        var corpses = 0;
        foreach (var target in Targets(ctx, effect))
        {
            if (feeds && target == ctx.Caster)
                continue;

            _gibbing.Gib(target, user: ctx.Caster);
            corpses++;
        }

        if (corpses == 0 || !feeds)
            return;

        var heal = effect.HealPerCorpse * corpses;
        var damage = new DamageSpecifier();
        damage.DamageDict["Blunt"] = FixedPoint2.New(-heal * 0.5f);
        damage.DamageDict["Slash"] = FixedPoint2.New(-heal * 0.25f);
        damage.DamageDict["Heat"] = FixedPoint2.New(-heal * 0.25f);
        _damageable.TryChangeDamage(ctx.Caster, damage, true, origin: ctx.Caster);
        if (heal > 0f)
            MendLimbs(ctx.Caster, heal, true);
        if (effect.BloodPerCorpse > 0f && TryNormalBlood(ctx.Caster, out var bloodstream, out var normal))
            _bloodstream.TryModifyBloodLevel((ctx.Caster, bloodstream), FixedPoint2.New(normal * effect.BloodPerCorpse * corpses));
    }

    private void ApplyAge(RuneCastContext ctx, RuneAgeEffect effect)
    {
        var end = Timing.CurTime + TimeSpan.FromSeconds(effect.Duration * ctx.DurationScale);
        foreach (var target in Targets(ctx, effect))
        {
            var pace = EnsureComp<RuneWalkPaceComponent>(target);
            if (TryComp<MovementSpeedModifierComponent>(target, out var move) && move.BaseSprintSpeed > 0f)
                pace.Sprint = move.BaseWalkSpeed / move.BaseSprintSpeed;
            pace.End = end;
            Dirty(target, pace);
            _movement.RefreshMovementSpeedModifiers(target);
            WhitenHair(target);
        }
    }

    private void WhitenHair(EntityUid target)
    {
        if (!TryComp<HumanoidAppearanceComponent>(target, out var humanoid))
            return;

        var white = Color.White;
        if (humanoid.MarkingSet.TryGetCategory(MarkingCategories.Hair, out var hair))
        {
            foreach (var marking in hair)
                marking.SetColor(white);
        }

        var hasBeard = humanoid.MarkingSet.TryGetCategory(MarkingCategories.FacialHair, out var beard) && beard.Count > 0;
        if (hasBeard)
        {
            foreach (var marking in beard!)
                marking.SetColor(white);
        }
        else if (humanoid.Sex == Sex.Male)
        {
            _humanoid.AddMarking(target, "HumanFacialHairWise", white, true, true, humanoid);
        }

        Dirty(target, humanoid);
    }

    private void ApplyHostile(RuneCastContext ctx, RuneHostileEffect effect)
    {
        var end = Timing.CurTime + TimeSpan.FromSeconds(effect.Duration * ctx.DurationScale);
        foreach (var target in Targets(ctx, effect))
        {
            if (target == ctx.Caster || HasComp<RuneHostileComponent>(target))
                continue;

            var hostile = EnsureComp<RuneHostileComponent>(target);
            hostile.End = end;
            hostile.NextSwing = Timing.CurTime;
            hostile.Combat = _combatMode.IsInCombatMode(target);
            if (TryComp<NpcFactionMemberComponent>(target, out var member))
                hostile.Factions = new HashSet<ProtoId<NpcFactionPrototype>>(member.Factions);

            _faction.ClearFactions(target, false);
            _faction.AddFaction(target, FeralFaction.Id);
        }
    }

    private void ApplyMayhem(RuneCastContext ctx, RuneMayhemEffect effect)
    {
        var duration = TimeSpan.FromSeconds(effect.Duration * ctx.DurationScale);
        foreach (var target in Targets(ctx, effect))
        {
            if (target == ctx.Caster ||
                _mobState.IsDead(target) ||
                !HasComp<HandsComponent>(target) ||
                HasComp<LavalandMayhemAffectedComponent>(target))
                continue;

            foreach (var held in _hands.EnumerateHeld(target).ToList())
                _hands.TryDrop(target, held, checkActionBlocker: false);

            var weapon = Spawn(effect.Weapon, Transform(target).Coordinates);
            EnsureComp<UnremoveableComponent>(weapon);
            EnsureComp<TimedDespawnComponent>(weapon).Lifetime = (float) duration.TotalSeconds;
            _hands.PickupOrDrop(target, weapon, checkActionBlocker: false);

            if (effect.Reagent is { } reagent)
                Inject(target, reagent, effect.Amount * ctx.Power);

            var affected = EnsureComp<LavalandMayhemAffectedComponent>(target);
            affected.Weapon = weapon;
            affected.EndsAt = Timing.CurTime + duration;
            _popup.PopupEntity(Loc.GetString("lavaland-mayhem-start"), target, target, PopupType.LargeCaution);
        }
    }

    private void UpdateAge()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<RuneWalkPaceComponent>();
        while (query.MoveNext(out var uid, out var pace))
        {
            if (now < pace.End && !TerminatingOrDeleted(uid))
                continue;

            RemCompDeferred<RuneWalkPaceComponent>(uid);
            _movement.RefreshMovementSpeedModifiers(uid);
        }
    }

    private void UpdateHostile()
    {
        var now = Timing.CurTime;
        var query = EntityQueryEnumerator<RuneHostileComponent>();
        while (query.MoveNext(out var uid, out var hostile))
        {
            if (now < hostile.End && !TerminatingOrDeleted(uid))
            {
                if (now >= hostile.NextSwing && HasComp<ActorComponent>(uid))
                {
                    hostile.NextSwing = now + TimeSpan.FromSeconds(HostileSwingInterval);
                    HostileSwing(uid);
                }

                continue;
            }

            _faction.ClearFactions(uid, false);
            if (hostile.Factions.Count > 0)
                _faction.AddFactions(uid, hostile.Factions);
            if (!hostile.Combat && HasComp<ActorComponent>(uid))
                _combatMode.SetInCombatMode(uid, false);
            RemCompDeferred<RuneHostileComponent>(uid);
        }
    }

    private void HostileSwing(EntityUid uid)
    {
        if (_mobState.IsIncapacitated(uid) ||
            !_melee.TryGetWeapon(uid, out var weaponUid, out var weapon) ||
            weapon.NextAttack > Timing.CurTime)
            return;

        var from = _transform.GetMapCoordinates(uid);
        EntityUid? victim = null;
        var best = float.MaxValue;
        foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(from, weapon.Range))
        {
            if (mob.Owner == uid || _mobState.IsDead(mob, mob.Comp))
                continue;

            var distance = (_transform.GetWorldPosition(mob) - from.Position).LengthSquared();
            if (distance >= best)
                continue;

            victim = mob;
            best = distance;
        }

        if (victim is not { } target)
            return;

        _combatMode.SetInCombatMode(uid, true);
        _rotateTo.TryFaceCoordinates(uid, _transform.GetWorldPosition(target));
        _melee.AttemptLightAttack(uid, weaponUid, weapon, target);
    }

    private List<EntityUid> Targets(RuneCastContext ctx, RuneTargetedEffect effect)
    {
        var found = FindTargets(ctx, effect);
        if (effect.OnlyDead)
            found.RemoveAll(uid => !_mobState.IsDead(uid));

        foreach (var target in found)
            Touch(ctx, target);

        return found;
    }

    private void ApplyDecay(RuneCastContext ctx, RuneDecayEffect effect)
    {
        var center = effect.AroundCaster ? _transform.GetMapCoordinates(ctx.Caster) : _transform.ToMapCoordinates(ctx.Point);
        foreach (var target in _lookup.GetEntitiesInRange<DamageableComponent>(center, effect.Radius * ctx.RangeScale))
        {
            if (target.Owner == ctx.Caster || HasComp<MobStateComponent>(target))
                continue;

            _damageable.TryChangeDamage(target.Owner, effect.Damage * ctx.Power, origin: ctx.Caster);
        }
    }

    private void ApplyBarrage(RuneCastContext ctx, RuneBarrageEffect effect)
    {
        var center = _transform.ToMapCoordinates(ctx.Point);
        var count = effect.Count + ctx.Extra * 2;
        var radius = effect.Radius * ctx.RangeScale;
        var prototype = effect.Prototype;
        var power = ctx.Power;
        var caster = ctx.Caster;

        var ward = EnsureComp<RuneBlastWardComponent>(ctx.Caster);
        var end = Timing.CurTime + TimeSpan.FromSeconds(effect.Interval * count + BlastWardTail);
        if (ward.End < end)
            ward.End = end;

        for (var i = 0; i < count; i++)
        {
            var offset = _random.NextVector2(radius);
            var at = new MapCoordinates(center.Position + offset, center.MapId);
            Robust.Shared.Timing.Timer.Spawn(TimeSpan.FromSeconds(effect.Interval * i), () =>
            {
                if (!_map.MapExists(at.MapId))
                    return;

                var strike = Spawn(prototype, at);
                if (MathF.Abs(power - 1f) <= 0.01f || !TryComp<SpawnOnDespawnComponent>(strike, out var spawn))
                    return;

                var scaled = EnsureComp<RuneScaledBlastComponent>(strike);
                scaled.Prototype = spawn.Prototype;
                scaled.Power = power;
                scaled.Caster = caster;
                RemComp<SpawnOnDespawnComponent>(strike);
            });
        }
    }

    private List<EntityUid> FindTargets(RuneCastContext ctx, RuneTargetedEffect effect)
    {
        var result = new List<EntityUid>();
        var mode = effect.Target == RuneEffectTarget.Auto ? ctx.AutoTarget : effect.Target;
        switch (mode)
        {
            case RuneEffectTarget.Caster:
                result.Add(ctx.Caster);
                return result;
            case RuneEffectTarget.Target:
                if (ctx.Target is { } target && !TerminatingOrDeleted(target))
                    result.Add(target);
                return result;
        }

        var center = mode == RuneEffectTarget.AroundCaster
            ? _transform.GetMapCoordinates(ctx.Caster)
            : _transform.ToMapCoordinates(ctx.Point);

        foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(center, effect.Radius * ctx.RangeScale))
        {
            if (mob.Owner == ctx.Caster && !effect.IncludeCaster)
                continue;

            result.Add(mob);
        }

        if (effect.IncludeCaster && !result.Contains(ctx.Caster) && mode == RuneEffectTarget.AroundCaster)
            result.Add(ctx.Caster);

        return result;
    }

    private void ApplyProjectile(RuneCastContext ctx, RuneProjectileEffect effect)
    {
        var from = _transform.GetMapCoordinates(ctx.Caster);
        var to = _transform.ToMapCoordinates(ctx.Point);
        var direction = to.Position - from.Position;
        if (direction.LengthSquared() < 0.01f)
            direction = Transform(ctx.Caster).LocalRotation.ToWorldVec();

        var count = Math.Max(1, effect.Count + ctx.Extra);
        var velocity = _physics.GetMapLinearVelocity(ctx.Caster);
        var spread = MathHelper.DegreesToRadians(effect.Spread);
        var power = count > 1 && ctx.Extra > 0 ? ctx.Power * 0.6f : ctx.Power;
        var reach = (ctx.Composition?.Spell?.Range ?? ProjectileReach) * ctx.RangeScale;

        for (var i = 0; i < count; i++)
        {
            var angle = count == 1 ? 0f : spread * (i - (count - 1) / 2f);
            var shot = new Angle(angle).RotateVec(direction);
            var ent = Spawn(effect.Prototype, from);
            EnsureComp<TimedDespawnComponent>(ent).Lifetime = reach / MathF.Max(1f, effect.Speed);
            if (effect.Tint && ctx.Composition is { } tinted)
            {
                var color = (tinted.Second ?? tinted.Element).Color;
                var tint = EnsureComp<RuneTintComponent>(ent);
                tint.Color = color;
                tint.Strength = 1f;
                Dirty(ent, tint);
                _pointLight.SetColor(ent, color);
            }

            if (TryComp<ProjectileComponent>(ent, out var projectile) && MathF.Abs(power - 1f) > 0.01f)
                projectile.Damage *= power;

            ScaleProjectilePayload(ent, power);

            TagSource(ent, ctx, effect.OnHit, power / MathF.Max(0.01f, ctx.Power) * ctx.PowerScale, effect.OnLand);
            _gun.ShootProjectile(ent, shot, velocity, ctx.Caster, ctx.Caster, effect.Speed);
        }
    }

    private void ScaleProjectilePayload(EntityUid ent, float power)
    {
        if (MathF.Abs(power - 1f) <= 0.01f || !TryComp<ExplosiveComponent>(ent, out var explosive))
            return;

        var node = _serialization.WriteValueAs<MappingDataNode>(explosive, alwaysWrite: true);
        node["totalIntensity"] = new ValueDataNode((explosive.TotalIntensity * power).ToString(CultureInfo.InvariantCulture));
        node["maxIntensity"] = new ValueDataNode((explosive.MaxIntensity * power).ToString(CultureInfo.InvariantCulture));
        AddComp(ent, _serialization.Read<ExplosiveComponent>(node, notNullableOverride: true), true);
    }

    private void ApplySpawn(RuneCastContext ctx, RuneSpawnEffect effect)
    {
        var pattern = effect.Pattern == RuneSpawnPattern.Auto ? ctx.AutoPattern : effect.Pattern;
        var size = pattern switch
        {
            RuneSpawnPattern.LineInFront or RuneSpawnPattern.LineAtPoint => effect.Size + ctx.Extra * 2,
            RuneSpawnPattern.RingAroundCaster or RuneSpawnPattern.RingAtPoint => effect.Size + ctx.Extra + (ctx.Power > 1.01f ? 1 : 0),
            _ => effect.Size + ctx.Extra,
        };

        var positions = Positions(ctx, pattern, size, effect.Rows, effect.Span);
        if (pattern is RuneSpawnPattern.AtPoint or RuneSpawnPattern.AtCaster && ctx.Extra > 0)
            positions.AddRange(SwarmPositions(ctx, pattern, ctx.Extra));

        foreach (var (coords, blocked) in positions)
        {
            if (blocked && effect.SkipBlocked)
                continue;

            SpawnSummoned(ctx, effect.Prototype, coords, ent =>
            {
                ScaleLifetime(ctx, ent, effect.Lifetime);
                ScaleSpawned(ctx, ent);

                if (effect.PassableByCaster)
                    EnsureComp<PreventCollideComponent>(ent).Uid = ctx.Caster;

                BindSpawned(ctx, ent);
            });
        }
    }

    private List<(EntityCoordinates Coords, bool Blocked)> SwarmPositions(RuneCastContext ctx, RuneSpawnPattern pattern, int extra)
    {
        var around = Positions(ctx, pattern == RuneSpawnPattern.AtCaster ? RuneSpawnPattern.RingAroundCaster : RuneSpawnPattern.RingAtPoint, 1);
        around.RemoveAll(p => p.Blocked);
        _random.Shuffle(around);
        var result = new List<(EntityCoordinates, bool)>();
        for (var i = 0; i < extra && around.Count > 0; i++)
            result.Add(around[i % around.Count]);

        return result;
    }

    private void ScaleSpawned(RuneCastContext ctx, EntityUid ent)
    {
        if (MathF.Abs(ctx.Power - 1f) > 0.01f)
        {
            if (TryComp<DamageContactsComponent>(ent, out var contacts))
                contacts.Damage *= ctx.Power;
            if (TryComp<SmokeComponent>(ent, out var smoke))
                smoke.SpreadAmount = Math.Max(1, (int) MathF.Round(smoke.SpreadAmount * (1f + (ctx.Power - 1f) * 2f)));
        }

        if (ctx.Extra > 0 && HasComp<MobStateComponent>(ent))
            WeakenSwarm(ent);

        Track(ctx, ent, HasComp<MobStateComponent>(ent) ? RuneTrack.Living : RuneTrack.Exists);
    }

    private void WeakenSwarm(EntityUid uid)
    {
        if (TryComp<MobThresholdsComponent>(uid, out var thresholds))
        {
            var scaled = new SortedDictionary<FixedPoint2, MobState>();
            foreach (var (damage, state) in thresholds.Thresholds)
                scaled[damage * SwarmWeakness] = state;

            _thresholds.SetMobStateThresholds(uid, scaled, thresholds);
        }

        if (TryComp<MeleeWeaponComponent>(uid, out var melee))
        {
            melee.Damage *= SwarmWeakness;
            Dirty(uid, melee);
        }
    }

    private void ScaleLifetime(RuneCastContext ctx, EntityUid ent, float? lifetime)
    {
        if (lifetime is { } seconds)
        {
            EnsureComp<TimedDespawnComponent>(ent).Lifetime = seconds * ctx.DurationScale;
            return;
        }

        if (MathF.Abs(ctx.DurationScale - 1f) > 0.01f && TryComp<TimedDespawnComponent>(ent, out var despawn))
            despawn.Lifetime *= ctx.DurationScale;

        ScaleBlaze(ent, ctx.DurationScale);
    }

    private void ApplySpawnRandom(RuneCastContext ctx, RuneSpawnRandomEffect effect)
    {
        var pattern = effect.Pattern == RuneSpawnPattern.Auto ? ctx.AutoPattern : effect.Pattern;
        var size = effect.PerTile && pattern is RuneSpawnPattern.LineInFront or RuneSpawnPattern.LineAtPoint
            ? effect.Size + ctx.Extra * 2
            : effect.Size + ctx.Extra;
        var positions = Positions(ctx, pattern, size, span: effect.Span);
        if (effect.SkipBlocked)
            positions.RemoveAll(p => p.Blocked);

        if (positions.Count == 0 || effect.Prototypes.Count == 0)
            return;

        var count = effect.PerTile ? positions.Count : effect.Count + ctx.Extra;
        if (!effect.PerTile)
            _random.Shuffle(positions);

        for (var i = 0; i < count; i++)
            SpawnRandomAt(ctx, effect, positions[i % positions.Count].Coords);
    }

    private void SpawnRandomAt(RuneCastContext ctx, RuneSpawnRandomEffect effect, EntityCoordinates coords)
    {
        float? lifetime = effect.LifetimeMax > effect.LifetimeMin
            ? _random.NextFloat(effect.LifetimeMin, effect.LifetimeMax)
            : effect.Lifetime;
        SpawnSummoned(ctx, _random.Pick(effect.Prototypes), coords, ent =>
        {
            ScaleLifetime(ctx, ent, lifetime);
            ScaleSpawned(ctx, ent);

            if (effect.NoGhostRole)
            {
                RemComp<GhostRoleComponent>(ent);
                RemComp<GhostTakeoverAvailableComponent>(ent);
            }

            BindSpawned(ctx, ent);
        });
    }

    private void SpawnSummoned(RuneCastContext ctx, EntProtoId prototype, EntityCoordinates coords, Action<EntityUid> setup)
    {
        var form = ctx.Composition?.Form;
        if (form?.SpawnPortal is not { } portalProto)
        {
            setup(Spawn(prototype, coords));
            return;
        }

        var map = _transform.ToMapCoordinates(coords);
        var portal = Spawn(portalProto, map);
        var color = ctx.Composition!.Element.Color;
        var tint = EnsureComp<RuneTintComponent>(portal);
        tint.Color = color;
        tint.Strength = 0.85f;
        Dirty(portal, tint);
        _pointLight.SetColor(portal, color);
        Track(ctx, portal, RuneTrack.Exists);

        var vanish = form.VanishOnCrit;
        Robust.Shared.Timing.Timer.Spawn(TimeSpan.FromSeconds(SummonPortalDelay), () =>
        {
            if (TerminatingOrDeleted(ctx.Caster))
                return;

            var ent = Spawn(prototype, map);
            if (vanish && HasComp<MobStateComponent>(ent))
                EnsureComp<RuneVanishOnCritComponent>(ent);

            setup(ent);
        });
    }

    private List<(EntityCoordinates Coords, bool Blocked)> Positions(RuneCastContext ctx, RuneSpawnPattern pattern, int size, int rows = 1, int span = 0)
    {
        if (pattern == RuneSpawnPattern.Auto)
            pattern = ctx.AutoPattern;

        var caster = _transform.GetMapCoordinates(ctx.Caster);
        var point = _transform.ToMapCoordinates(ctx.Point);
        if (point.MapId != caster.MapId)
            point = caster;

        var direction = point.Position - caster.Position;
        if (direction.LengthSquared() < 0.01f)
            direction = _transform.GetWorldRotation(ctx.Caster).ToWorldVec();

        var forward = MathF.Abs(direction.X) > MathF.Abs(direction.Y)
            ? new Vector2(MathF.Sign(direction.X), 0f)
            : new Vector2(0f, MathF.Sign(direction.Y));
        var side = new Vector2(-forward.Y, forward.X);
        var offsets = new List<Vector2>();

        switch (pattern)
        {
            case RuneSpawnPattern.AtCaster:
                offsets.Add(caster.Position);
                break;
            case RuneSpawnPattern.AtPoint:
                offsets.Add(point.Position);
                break;
            case RuneSpawnPattern.LineInFront:
            case RuneSpawnPattern.LineAtPoint:
            {
                var center = pattern == RuneSpawnPattern.LineInFront ? caster.Position + forward : point.Position;
                var half = Math.Max(0, size - 1) / 2;
                var depth = Math.Max(0, rows - 1) / 2;
                for (var row = -depth; row <= depth; row++)
                for (var i = -half; i <= half; i++)
                    offsets.Add(center + side * i + forward * row);
                break;
            }
            case RuneSpawnPattern.RingAroundCaster:
            {
                var radius = Math.Max(1, size);
                for (var x = -radius; x <= radius; x++)
                for (var y = -radius; y <= radius; y++)
                {
                    if (Math.Max(Math.Abs(x), Math.Abs(y)) == radius)
                        offsets.Add(caster.Position + new Vector2(x, y));
                }
                break;
            }
            case RuneSpawnPattern.RingAtPoint:
            {
                var radius = Math.Max(1, size);
                for (var x = -radius; x <= radius; x++)
                for (var y = -radius; y <= radius; y++)
                {
                    if (Math.Max(Math.Abs(x), Math.Abs(y)) == radius)
                        offsets.Add(point.Position + new Vector2(x, y));
                }
                break;
            }
            case RuneSpawnPattern.AreaAtPoint:
            {
                if (span > 1)
                {
                    var half = span / 2;
                    for (var x = -half; x < span - half; x++)
                    for (var y = -half; y < span - half; y++)
                        offsets.Add(point.Position + new Vector2(x, y));
                    break;
                }

                var radius = Math.Max(0, size - 1);
                for (var x = -radius; x <= radius; x++)
                for (var y = -radius; y <= radius; y++)
                    offsets.Add(point.Position + new Vector2(x, y));
                break;
            }
        }

        var result = new List<(EntityCoordinates, bool)>(offsets.Count);
        foreach (var world in offsets)
        {
            var map = new MapCoordinates(world, caster.MapId);
            if (_map.TryFindGridAt(map, out var gridUid, out var grid))
            {
                var tile = _map.CoordinatesToTile(gridUid, grid, map);
                var blocked = _turf.IsTileBlocked(gridUid, tile, CollisionGroup.Impassable, grid);
                result.Add((_map.GridTileToLocal(gridUid, grid, tile), blocked));
                continue;
            }

            result.Add((_transform.ToCoordinates(map), false));
        }

        return result;
    }

    private void ApplyPush(RuneCastContext ctx, RunePushEffect effect)
    {
        var center = AtPoint(ctx, effect.AtPoint, effect.Auto) ? _transform.ToMapCoordinates(ctx.Point) : _transform.GetMapCoordinates(ctx.Caster);
        Shove(ctx, center, effect.Speed * ctx.Power, effect.Radius * ctx.RangeScale, effect.Distance * ctx.Power);
        PushDisplaced(ctx, center, effect.Speed * ctx.Power, effect.Radius * ctx.RangeScale);
    }

    private void Shove(RuneCastContext ctx, MapCoordinates center, float speed, float radius, float? distance)
    {
        var targets = new HashSet<EntityUid>();
        foreach (var mob in _lookup.GetEntitiesInRange<MobMoverComponent>(center, radius))
            targets.Add(mob);
        foreach (var item in _lookup.GetEntitiesInRange<ItemComponent>(center, radius))
            targets.Add(item);

        foreach (var target in targets)
        {
            if (target == ctx.Caster || _container.IsEntityInContainer(target) || Transform(target).Anchored)
                continue;

            var direction = _transform.GetWorldPosition(target) - center.Position;
            if (direction.LengthSquared() < 0.001f)
            {
                direction = _transform.GetWorldPosition(target) - _transform.GetWorldPosition(ctx.Caster);
                if (direction.LengthSquared() < 0.001f)
                    continue;

                direction = Vector2.Normalize(direction) * 0.001f;
            }

            var throwDirection = speed < 0 ? -direction : Vector2.Normalize(direction) * (distance ?? (radius - direction.Length()) * ctx.Power);
            var before = new BeforeRepulseAttractThrownEvent(ctx.Caster, throwDirection, MathF.Abs(speed));
            RaiseLocalEvent(target, ref before);
            _throwing.TryThrow(target, throwDirection, MathF.Abs(speed), ctx.Caster, recoil: false, compensateFriction: true);
        }
    }

    private static bool AtPoint(RuneCastContext ctx, bool atPoint, bool auto)
    {
        if (!auto)
            return atPoint;

        return ctx.AutoTarget is not (RuneEffectTarget.AroundCaster or RuneEffectTarget.Caster);
    }

    private void ApplyTeleport(RuneCastContext ctx, RuneTeleportEffect effect)
    {
        switch (effect.Mode)
        {
            case RuneTeleportMode.CasterToPoint:
            {
                var xform = Transform(ctx.Caster);
                if (!CanBlink(ctx.Caster, ctx.Point))
                    return;

                _transform.SetCoordinates(ctx.Caster, ctx.Point);
                _transform.AttachToGridOrMap(ctx.Caster, xform);
                break;
            }
            case RuneTeleportMode.SwapWithTarget:
                if (ctx.Target is { } target && !TerminatingOrDeleted(target))
                {
                    var left = _transform.GetMapCoordinates(ctx.Caster);
                    var right = _transform.GetMapCoordinates(target);
                    _transform.SwapPositions(ctx.Caster, target);
                    if (effect.Pulse)
                    {
                        Shove(ctx, left, effect.PulseSpeed, effect.PulseRadius, null);
                        Shove(ctx, right, effect.PulseSpeed, effect.PulseRadius, null);
                    }
                }
                break;
            case RuneTeleportMode.ScatterCaster:
            {
                var center = _transform.GetMapCoordinates(ctx.Caster);
                for (var attempt = 0; attempt < 8; attempt++)
                {
                    var destination = new MapCoordinates(center.Position + _random.NextVector2(effect.Radius * 0.5f, effect.Radius), center.MapId);
                    if (!_map.TryFindGridAt(destination, out var gridUid, out var grid))
                        continue;

                    var tile = _map.CoordinatesToTile(gridUid, grid, destination);
                    if (_turf.IsTileBlocked(gridUid, tile, CollisionGroup.Impassable, grid))
                        continue;

                    _transform.SetCoordinates(ctx.Caster, _map.GridTileToLocal(gridUid, grid, tile));
                    break;
                }
                break;
            }
            case RuneTeleportMode.ScatterTargets:
            {
                var center = _transform.ToMapCoordinates(ctx.Point);
                var radius = effect.Radius * ctx.RangeScale;
                foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(center, effect.Reach * ctx.RangeScale))
                {
                    if (mob.Owner == ctx.Caster)
                        continue;

                    var origin = effect.FromTarget ? _transform.GetMapCoordinates(mob).Position : center.Position;
                    for (var attempt = 0; attempt < (effect.FromTarget ? 8 : 1); attempt++)
                    {
                        var offset = _random.NextVector2(radius * 0.5f, radius);
                        var destination = new MapCoordinates(origin + offset, center.MapId);
                        if (!_map.TryFindGridAt(destination, out var gridUid, out var grid))
                            continue;

                        var tile = _map.CoordinatesToTile(gridUid, grid, destination);
                        if (_turf.IsTileBlocked(gridUid, tile, CollisionGroup.Impassable, grid))
                            continue;

                        _transform.SetCoordinates(mob, _map.GridTileToLocal(gridUid, grid, tile));
                        break;
                    }
                }
                break;
            }
        }
    }

    private ComponentRegistry? ComponentSource(RuneComponentsEffect effect)
    {
        if (effect.Template is { } template && Proto.TryIndex(template, out var proto))
            return proto.Components;

        if (effect.FromAction is { } action &&
            Proto.TryIndex(action, out var actionProto) &&
            actionProto.TryGetComponent<EntityTargetActionComponent>(out var targeted, Factory) &&
            targeted.Event is ChangeComponentsSpellEvent change)
            return change.ToAdd;

        return null;
    }

    private void ApplyRecall(RuneCastContext ctx)
    {
        if (!TryComp<RuneCasterComponent>(ctx.Caster, out var caster))
            return;

        if (_hands.GetActiveItem(ctx.Caster) is { } held)
        {
            caster.Recalled = caster.Recalled == held ? null : held;
            _popup.PopupEntity(Loc.GetString(caster.Recalled == null ? "rune-recall-unmarked" : "rune-recall-marked", ("item", held)), ctx.Caster, ctx.Caster);
            return;
        }

        if (caster.Recalled is not { } item || TerminatingOrDeleted(item))
        {
            caster.Recalled = null;
            _popup.PopupEntity(Loc.GetString("rune-recall-none"), ctx.Caster, ctx.Caster, PopupType.SmallCaution);
            return;
        }

        _container.TryRemoveFromContainer(item, true);
        _transform.SetCoordinates(item, Transform(ctx.Caster).Coordinates);
        _hands.PickupOrDrop(ctx.Caster, item, checkActionBlocker: false);
    }

    private void ApplyCharge(RuneCastContext ctx, RuneChargeEffect effect)
    {
        foreach (var held in _hands.EnumerateHeld(ctx.Caster))
        {
            if (!_tag.HasTag(held, WandTag))
                continue;

            if (TryComp<BasicEntityAmmoProviderComponent>(held, out var ammo) && ammo.Count != null)
                _gun.UpdateBasicEntityAmmoCount((held, ammo), ammo.Count.Value + effect.Charges);
            else if (TryComp<LimitedChargesComponent>(held, out var charges))
                _charges.AddCharges((held, charges, null), effect.Charges);
        }
    }

    private void ApplyMindSwap(RuneCastContext ctx, RuneMindSwapEffect effect)
    {
        if (ctx.Target is not { } target || target == ctx.Caster || TerminatingOrDeleted(target) ||
            !_mind.TryGetMind(ctx.Caster, out var casterMind, out _))
            return;

        var targetHasMind = _mind.TryGetMind(target, out var targetMind, out _);
        MoveCaster(ctx.Caster, target);

        _mind.TransferTo(casterMind, target);
        if (targetHasMind)
            _mind.TransferTo(targetMind, ctx.Caster);

        var stun = TimeSpan.FromSeconds(effect.Stun);
        _stun.TryUpdateParalyzeDuration(target, stun);
        _stun.TryUpdateParalyzeDuration(ctx.Caster, stun);
    }

    private void MoveCaster(EntityUid from, EntityUid to)
    {
        if (!TryComp<RuneCasterComponent>(from, out var source))
            return;

        var copy = EnsureComp<RuneCasterComponent>(to);
        copy.Known = new HashSet<ProtoId<RunePrototype>>(source.Known);
        copy.Affinity = source.Affinity;
        copy.Weakness = source.Weakness;
        copy.Strain = source.Strain;
        copy.StrainChanged = source.StrainChanged;
        copy.Home = source.Home;
        copy.UltimateReady = source.UltimateReady;
        copy.Cooldowns = new Dictionary<string, RuneCooldown>(source.Cooldowns);
        copy.LastElement = source.LastElement;
        copy.LastSecond = source.LastSecond;
        copy.ElementStreak = source.ElementStreak;
        Dirty(to, copy);
        RemComp<RuneCasterComponent>(from);
    }

    private void ApplyComponents(EntityUid target, RuneComponentsEffect effect, float durationScale, float power, string? group = null)
    {
        if (ComponentSource(effect) is not { } source)
            return;

        var added = new List<string>();
        var registry = new ComponentRegistry();
        foreach (var (name, entry) in source)
        {
            if (!Factory.TryGetRegistration(name, out var registration) || HasComp(target, registration.Type))
                continue;

            registry.Add(name, entry);
            added.Add(name);
        }

        if (registry.Count == 0)
            return;

        EntityManager.AddComponents(target, registry, false);
        if (MathF.Abs(power - 1f) > 0.01f && registry.ContainsKey("RuneWard") && TryComp<RuneWardComponent>(target, out var ward))
        {
            ward.Strength = power;
            Dirty(target, ward);
        }

        if (effect.Duration is not { } duration)
            return;

        var end = Timing.CurTime + TimeSpan.FromSeconds(duration * durationScale);
        var timed = EnsureComp<RuneTimedComponentsComponent>(target);
        timed.Entries.Add(new RuneTimedEntry(added, end, effect.Alert, group));
        if (effect.Alert is { } alert)
            ShowCharm(target, alert, end);
    }

    private void UpdateTimedComponents()
    {
        var query = EntityQueryEnumerator<RuneTimedComponentsComponent>();
        while (query.MoveNext(out var uid, out var timed))
        {
            for (var i = timed.Entries.Count - 1; i >= 0; i--)
            {
                if (Timing.CurTime >= timed.Entries[i].End)
                    EndTimedEntry(uid, timed, i);
            }

            if (timed.Entries.Count == 0)
                RemCompDeferred<RuneTimedComponentsComponent>(uid);
        }
    }

    private void EndTimedEntry(EntityUid uid, RuneTimedComponentsComponent timed, int index)
    {
        var entry = timed.Entries[index];
        foreach (var name in entry.Added)
        {
            if (Factory.TryGetRegistration(name, out var registration))
                RemComp(uid, registration.Type);
        }

        timed.Entries.RemoveAt(index);
        if (entry.Alert is { } alert && !timed.Entries.Exists(e => e.Alert == alert))
            ClearCharm(uid, alert);
    }

    private void ApplyAnimate(RuneCastContext ctx, RuneAnimateEffect effect)
    {
        if (!Proto.TryIndex(effect.Template, out var template))
            return;

        var center = _transform.ToMapCoordinates(ctx.Point);
        var candidates = new List<(EntityUid Uid, float Distance)>();
        foreach (var item in _lookup.GetEntitiesInRange<AnimateableComponent>(center, effect.Radius * ctx.RangeScale))
        {
            if (!CanAnimate(item))
                continue;

            candidates.Add((item, (_transform.GetWorldPosition(item) - center.Position).LengthSquared()));
        }

        candidates.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        var count = Math.Min(candidates.Count, effect.Count + ctx.Extra);
        var change = AnimateBase();
        for (var i = 0; i < count; i++)
        {
            var uid = candidates[i].Uid;
            var animated = SnapshotAnimated(uid, change, template);
            var size = AnimateSize(uid);
            if (change != null)
            {
                foreach (var name in change.ToRemove)
                {
                    if (Factory.TryGetRegistration(name, out var registration))
                        RemComp(uid, registration.Type);
                }

                EntityManager.AddComponents(uid, change.ToAdd, false);
            }

            EntityManager.AddComponents(uid, template.Components, true);
            var weakness = ctx.Extra > 0 ? SwarmWeakness : 1f;
            ScaleAnimateHealth(uid, size * weakness);
            ScaleAnimateDamage(uid, size, weakness);
            animated.End = Timing.CurTime + TimeSpan.FromSeconds(effect.Lifetime * ctx.DurationScale);
            AddComp(uid, animated, true);
            Track(ctx, uid, RuneTrack.Animated);
            if (TryComp<RuneAnimateStrikeComponent>(uid, out var strike))
                strike.Caster = ctx.Caster;

            if (TryComp<RuneWallBreakerComponent>(uid, out var breaker))
                breaker.Caster = ctx.Caster;

            if (ctx.Element != null && Proto.TryIndex<RunePrototype>(ctx.Element, out var element))
            {
                var tint = EnsureComp<RuneTintComponent>(uid);
                tint.Color = element.Color;
                Dirty(uid, tint);
            }
        }

        if (count == 0)
            _popup.PopupEntity(Loc.GetString("rune-animate-nothing"), ctx.Caster, ctx.Caster, PopupType.SmallCaution);
    }

    private ChangeComponentsSpellEvent? AnimateBase()
    {
        if (!Proto.TryIndex(AnimateAction, out var action) ||
            !action.TryGetComponent<EntityTargetActionComponent>(out var target, Factory))
            return null;

        return target.Event as ChangeComponentsSpellEvent;
    }

    private bool CanAnimate(EntityUid uid)
    {
        if (HasComp<MindContainerComponent>(uid) || HasComp<AnimateComponent>(uid) || _tag.HasTag(uid, AnimateBlacklistTag) ||
            _container.IsEntityInContainer(uid))
            return false;

        foreach (var name in AnimateBlacklist)
        {
            if (Factory.TryGetRegistration(name, out var registration) && HasComp(uid, registration.Type))
                return false;
        }

        return !HasComp<MovementSpeedModifierComponent>(uid);
    }

    private void ScaleAnimateHealth(EntityUid uid, float size)
    {
        if (!TryComp<DestructibleComponent>(uid, out var destructible))
            return;

        foreach (var threshold in destructible.Thresholds)
        {
            if (threshold.Trigger is DamageTrigger trigger)
                trigger.Damage *= AnimateHealthScale * size;
        }
    }

    private void ApplyPolymorph(RuneCastContext ctx, EntityUid target, RunePolymorphEffect effect)
    {
        var id = target == ctx.Caster && effect.OnCaster is { } own ? own : effect.Polymorph;
        EntityUid? result;
        if (!effect.ScaleDuration || !Proto.TryIndex(id, out var proto) || proto.Configuration.Duration is not { } duration)
        {
            result = _polymorph.PolymorphEntity(target, id);
        }
        else
        {
            var configuration = proto.Configuration with { Duration = (int) MathF.Round(duration * ctx.DurationScale) };
            result = _polymorph.PolymorphEntity(target, configuration);
        }

        if (result is not { } morphed)
            return;

        ScaleMorphHealth(target, morphed);
        if (TerminatingOrDeleted(morphed))
            return;

        RemComp<GhostRoleComponent>(morphed);
        RemComp<GhostTakeoverAvailableComponent>(morphed);
        EnsureComp<RuneMorphDropComponent>(morphed);
        Track(ctx, morphed, RuneTrack.Exists);

        if (effect.Petrify)
            EnsureComp<RunePetrifiedComponent>(morphed);

        if (effect.LeaveContainer)
            _container.TryRemoveFromContainer(morphed, true);

        if (effect.Feral && morphed != ctx.Caster)
            MakeFeral(morphed);
    }

    private const float MorphHealthFraction = 0.5f;

    private void ScaleMorphHealth(EntityUid original, EntityUid morphed)
    {
        if (HasComp<SpectralComponent>(morphed) ||
            !TryComp<MobThresholdsComponent>(original, out var source) ||
            !TryComp<MobThresholdsComponent>(morphed, out var morphThresholds) ||
            !TryComp<DamageableComponent>(original, out var damage) ||
            !_thresholds.TryGetThresholdForState(original, MobState.Dead, out var dead, source) ||
            dead <= 0)
            return;

        var scaled = new SortedDictionary<FixedPoint2, MobState>();
        foreach (var (threshold, state) in source.Thresholds)
            scaled[threshold * MorphHealthFraction] = state;

        if (!scaled.ContainsValue(MobState.Dead))
            return;

        _thresholds.SetMobStateThresholds(morphed, scaled, morphThresholds);
        _damageable.SetDamage(morphed, damage.Damage * MorphHealthFraction);
    }

    private void MakeFeral(EntityUid morphed)
    {
        _faction.ClearFactions(morphed, false);
        _faction.AddFaction(morphed, FeralFaction.Id);

        var htn = EnsureComp<HTNComponent>(morphed);
        htn.RootTask = new HTNCompoundTask { Task = FeralCompound };

        if (_mind.TryGetMind(morphed, out var mindId, out var mind))
        {
            var eye = Spawn(FeralEye, Transform(morphed).Coordinates);
            _transform.SetParent(eye, morphed);
            _mind.Visit(mindId, eye, mind);
        }

        _npc.WakeNPC(morphed, htn);
    }

    private void GrantImmortality(EntityUid target, float seconds)
    {
        if (seconds <= 0f)
            return;

        var granted = !HasComp<GodmodeComponent>(target);
        var immortality = EnsureComp<RuneImmortalityComponent>(target);
        if (granted)
            immortality.Granted = true;

        immortality.End = Timing.CurTime + TimeSpan.FromSeconds(seconds);
        if (immortality.Granted)
            _godmode.EnableGodmode(target);

        ShowCharm(target, ImmortalAlert, immortality.End);
    }

    private void UpdateImmortality()
    {
        var query = EntityQueryEnumerator<RuneImmortalityComponent>();
        while (query.MoveNext(out var uid, out var immortality))
        {
            if (Timing.CurTime < immortality.End)
                continue;

            if (immortality.Granted)
                _godmode.DisableGodmode(uid);

            ClearCharm(uid, ImmortalAlert);
            RemCompDeferred<RuneImmortalityComponent>(uid);
        }
    }

    private void ApplyLightning(RuneCastContext ctx, RuneLightningEffect effect)
    {
        var center = _transform.ToMapCoordinates(ctx.Point);
        var origin = Spawn(null, center);
        EnsureComp<TimedDespawnComponent>(origin).Lifetime = 2f;

        var mobs = new List<EntityUid>();
        var others = new List<EntityUid>();
        foreach (var target in _lookup.GetEntitiesInRange<LightningTargetComponent>(center, effect.Range * ctx.RangeScale))
        {
            if (target.Owner == ctx.Caster || _container.IsEntityInContainer(target))
                continue;

            if (HasComp<MobStateComponent>(target) && !_mobState.IsDead(target))
                mobs.Add(target);
            else
                others.Add(target);
        }

        _random.Shuffle(mobs);
        _random.Shuffle(others);
        mobs.AddRange(others);

        var bolts = Math.Max(1, (int) MathF.Ceiling((effect.Bolts + ctx.Extra) * ctx.Power));
        _lightningOwner = ctx.Caster;
        try
        {
            for (var i = 0; i < bolts && mobs.Count > 0; i++)
                _lightning.ShootLightning(origin, mobs[i % mobs.Count], effect.Prototype);
        }
        finally
        {
            _lightningOwner = null;
        }
    }

    private void ApplySpeak(RuneCastContext ctx, RuneSpeakEffect effect)
    {
        if (!Proto.TryIndex(effect.Lines, out var lines) || lines.Values.Count == 0)
            return;

        foreach (var target in Targets(ctx, effect))
        {
            var line = Loc.GetString(_random.Pick(lines.Values));
            _chat.TrySendInGameICMessage(target, line, InGameICChatType.Speak, false, ignoreActionBlocker: true);
        }
    }
}
