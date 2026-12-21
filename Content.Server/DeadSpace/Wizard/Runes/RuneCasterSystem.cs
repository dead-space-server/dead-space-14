// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Systems;
using Content.Shared.ActionBlocker;
using Content.Shared.Administration;
using Content.Shared.Stunnable;
using Content.Shared.Damage;
using Content.Shared.Database;
using Content.Shared.Damage.Components;
using Content.Shared.FixedPoint;
using Content.Shared.GameTicking;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Actions;
using Content.Shared.DeadSpace.Wizard.Runes;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Item;
using Content.Shared.Physics;
using Content.Shared.Magic.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.MouseRotator;
using Content.Shared.Popups;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Wizard.Runes;

public sealed partial class RuneCasterSystem : SharedRuneCasterSystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private MetaDataSystem _meta = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private MobThresholdSystem _thresholds = default!;
    [Dependency] private RotateToFaceSystem _rotateTo = default!;

    private static readonly ProtoId<RuneSurgePrototype> MisfireSurge = "WizardRuneSurge";
    private const string BloodDamage = "Slash";
    private readonly HashSet<string> _usedThisRound = new();
    private const float FatalMinimumStrain = 35f;
    private const float SyllableInterval = 0.25f;
    private const float FizzleStrain = 3f;
    private const float MismatchStrain = 6f;
    private bool _quiet;
    private string? _failure;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RuneCasterComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<RuneCasterComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<RuneCasterComponent, RuneLearnProductEvent>(OnLearn);

        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
        SubscribeNetworkEvent<RuneDrawnMessage>(OnDrawn);
        SubscribeNetworkEvent<RuneFizzleMessage>(OnFizzle);
        SubscribeNetworkEvent<RuneCastMessage>(OnCast);
        SubscribeNetworkEvent<RuneFaceMessage>(OnFace);

        InitializeEffects();
        InitializeTimeStop();
        InitializeShields();
        InitializeMarks();
        InitializeSigil();
        InitializeHazards();
        InitializeScrolls();
        InitializeCreatures();
        InitializeDoom();
        InitializeActive();
        InitializeSlip();
        InitializeOrb();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        UpdateMarks();
        UpdateSlip();
        UpdateSigils();
        UpdateHazards();
        UpdateBlastWards();
        UpdateTimedComponents();
        UpdateImmortality();
        UpdateShields();
        UpdateRegeneration();
        UpdateBlood(frameTime);
        UpdateTimeStop(frameTime);
        UpdateArena();
        UpdateCreatures(frameTime);
        UpdateDoom();
        UpdateScrollHats();
        UpdateActive();
        UpdateMirrors();
        UpdateOrb();
        UpdateEtherFloor();
        UpdateToss();
        UpdateHostile();
        UpdateAge();
    }

    private void OnMapInit(Entity<RuneCasterComponent> ent, ref MapInitEvent args)
    {
        _actions.AddAction(ent, ref ent.Comp.CircleActionEntity, ent.Comp.CircleAction);
        if (!HasComp<Content.Server.DeadSpace.Changeling.ChangelingRunePowerComponent>(ent))
        {
            _actions.AddAction(ent, ref ent.Comp.AstralActionEntity, ent.Comp.AstralAction);
            ent.Comp.Home ??= Transform(ent).Coordinates;
        }

        var pool = ent.Comp.AffinityPool.ToList();
        if (pool.Count >= 2)
        {
            _random.Shuffle(pool);
            ent.Comp.Affinity = pool[0];
            ent.Comp.Weakness = pool[1];
        }

        Dirty(ent);
    }

    private void OnShutdown(Entity<RuneCasterComponent> ent, ref ComponentShutdown args)
    {
        _actions.RemoveAction(ent.Owner, ent.Comp.CircleActionEntity);
        _actions.RemoveAction(ent.Owner, ent.Comp.AstralActionEntity);
    }

    private void OnLearn(Entity<RuneCasterComponent> ent, ref RuneLearnProductEvent args)
    {
        if (!Proto.TryIndex(args.Rune, out var rune) || !ent.Comp.Known.Add(args.Rune))
            return;

        Dirty(ent);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(ent):user} learned rune {args.Rune}");
        _popup.PopupEntity(Loc.GetString("rune-learned", ("rune", Loc.GetString(rune.Name))), ent, ent, PopupType.Medium);
    }

    private bool TryGetCaster(EntitySessionEventArgs args, out Entity<RuneCasterComponent> caster)
    {
        caster = default;
        if (args.SenderSession.AttachedEntity is not { } user || !TryComp<RuneCasterComponent>(user, out var comp))
            return false;

        caster = (user, comp);
        return true;
    }

    private bool ValidChain(RuneCasterComponent caster, IReadOnlyList<string> chain)
    {
        if (chain.Count == 0 || chain.Count > caster.MaxRunes)
            return false;

        var prefix = new List<string>(chain.Count);
        foreach (var id in chain)
        {
            if (!Knows(caster, id) ||
                !Proto.TryIndex<RunePrototype>(id, out var rune) ||
                NextKind(prefix, caster.MaxRunes) != rune.Kind ||
                rune.Fusion && prefix.Count != 2)
                return false;

            prefix.Add(id);
        }

        return true;
    }

    private bool CanWeave(EntityUid uid)
    {
        return _blocker.CanConsciouslyPerformAction(uid)
            && !HasComp<StunnedComponent>(uid)
            && !HasComp<AdminFrozenComponent>(uid)
            && !HasComp<RuneFrozenComponent>(uid)
            && !HasComp<RunePetrifiedComponent>(uid);
    }

    private void OnDrawn(RuneDrawnMessage msg, EntitySessionEventArgs args)
    {
        if (!TryGetCaster(args, out var caster) ||
            msg.Index != msg.Chain.Count - 1 ||
            msg.Chain[^1] != msg.Rune ||
            !ValidChain(caster.Comp, msg.Chain) ||
            !CanWeave(caster))
            return;

        DrawSigil(caster, msg.Chain);

        if (Timing.CurTime < caster.Comp.NextSyllable)
            return;

        caster.Comp.NextSyllable = Timing.CurTime + TimeSpan.FromSeconds(SyllableInterval);

        if (!_blocker.CanSpeak(caster))
            return;

        var runes = ResolveRunes(msg.Chain);
        TryCompose(msg.Chain, out var composition);
        var loudness = ComputeLoudness(runes, composition?.Spell);
        var absurdity = ComputeAbsurdity(runes, composition?.Spell);
        Shout(caster, Loc.GetString(runes[^1].Syllable), loudness, absurdity, msg.Chain.Count);
    }

    private void OnFizzle(RuneFizzleMessage msg, EntitySessionEventArgs args)
    {
        if (!TryGetCaster(args, out var caster) || Timing.CurTime < caster.Comp.NextSyllable)
            return;

        caster.Comp.NextSyllable = Timing.CurTime + TimeSpan.FromSeconds(SyllableInterval);
        SetStrain(caster, caster.Comp, GetStrain(caster.Comp) + FizzleStrain);
        StumbleSigil(caster);
    }

    private void OnFace(RuneFaceMessage msg, EntitySessionEventArgs args)
    {
        if (!TryGetCaster(args, out var caster) || HasComp<MouseRotatorComponent>(caster) || !CanWeave(caster))
            return;

        _rotateTo.TryFaceAngle(caster, msg.Rotation);
    }

    private void OnCast(RuneCastMessage msg, EntitySessionEventArgs args)
    {
        if (!TryGetCaster(args, out var caster))
            return;

        if (!ValidChain(caster.Comp, msg.Runes))
        {
            EndSigil(caster, RuneSigilState.Fizzle);
            Reply(args, false, Loc.GetString("rune-cast-unknown"));
            return;
        }

        var target = GetCoordinates(msg.Target);

        if (!CanWeave(caster))
        {
            Reply(args, false, Loc.GetString("rune-cast-incapacitated"));
            return;
        }

        if (!TryCompose(msg.Runes, out var composition) || composition.Spell == null)
        {
            SetStrain(caster, caster.Comp, GetStrain(caster.Comp) + MismatchStrain);
            StumbleSigil(caster);
            Reply(args, false, Loc.GetString("rune-cast-mismatch"));
            return;
        }

        if (!_blocker.CanSpeak(caster))
        {
            Reply(args, false, Loc.GetString("rune-cast-mute"));
            return;
        }

        _quiet = true;
        _failure = null;
        try
        {
            var cast = TryCast(caster, composition, target, false);
            Reply(args, cast, _failure);
        }
        finally
        {
            _quiet = false;
        }
    }

    private void Reply(EntitySessionEventArgs args, bool success, string? reason)
    {
        RaiseNetworkEvent(new RuneCastResultEvent(success, reason), args.SenderSession);
    }

    private bool Fail(EntityUid caster, string message)
    {
        _failure = message;
        if (!_quiet)
            _popup.PopupEntity(message, caster, caster, PopupType.SmallCaution);

        return false;
    }

    private bool TryCast(Entity<RuneCasterComponent> caster, RuneComposition composition, EntityCoordinates target, bool scroll)
    {
        var spell = composition.Spell!;
        var ultimate = composition.Form.Ultimate;

        if (!_arenaCastsEnabled && spell.ID == "RuneUltimateArena")
        {
            return Fail(caster, Loc.GetString("rune-cast-arena-disabled"));
        }

        if (HasComp<RuneArenaFighterComponent>(caster))
        {
            return Fail(caster, Loc.GetString("rune-arena-no-magic"));
        }

        if (ultimate && Timing.CurTime < caster.Comp.UltimateReady)
        {
            var left = (int) MathF.Ceiling((float) (caster.Comp.UltimateReady - Timing.CurTime).TotalSeconds);
            return Fail(caster, Loc.GetString("rune-ultimate-cooldown", ("seconds", left)));
        }

        if (spell.RequiresWounded > 0f && !IsWounded(caster, spell.RequiresWounded))
        {
            return Fail(caster, Loc.GetString("rune-cast-not-wounded"));
        }

        if (spell.OncePerRound && _usedThisRound.Contains(spell.ID))
        {
            return Fail(caster, Loc.GetString("rune-cast-once"));
        }

        if (caster.Comp.PortalPending is { } pending && !spell.Effects.Exists(e => e is RunePortalEffect))
        {
            QueueDel(pending);
            caster.Comp.PortalPending = null;
            _popup.PopupEntity(Loc.GetString("rune-portal-fizzled"), caster, caster, PopupType.SmallCaution);
        }

        if (spell.RequiresClothes && !WearsRobes(caster))
        {
            return Fail(caster, Loc.GetString("spell-requirements-failed"));
        }

        if (caster.Comp.Cooldowns.TryGetValue(composition.Key, out var cooldown) && Timing.CurTime < cooldown.Ready)
        {
            if (Timing.CurTime < cooldown.Active)
            {
                var running = (int) MathF.Ceiling((float) (cooldown.Active - Timing.CurTime).TotalSeconds);
                return Fail(caster, Loc.GetString("rune-cast-active", ("seconds", running)));
            }

            var left = (int) MathF.Ceiling((float) (cooldown.Ready - Timing.CurTime).TotalSeconds);
            return Fail(caster, Loc.GetString("rune-cast-cooldown", ("seconds", left)));
        }

        if (spell.Targeting == RuneTargeting.Self)
        {
            target = Transform(caster).Coordinates;
        }
        else
        {
            var from = _transform.GetMapCoordinates(caster);
            var to = _transform.ToMapCoordinates(target);
            if (from.MapId != to.MapId || (from.Position - to.Position).Length() > spell.Range * composition.RangeScale + 0.5f)
            {
                return Fail(caster, Loc.GetString("rune-cast-range"));
            }

            if ((to.Position - from.Position).LengthSquared() > 0.01f)
                _rotateTo.TryFaceCoordinates(caster, to.Position);
        }

        var entity = FindTarget(caster, target, spell.Targeting == RuneTargeting.EntityOrSelf, spell.SnapRadius);
        if (entity == null && spell.Targeting is RuneTargeting.Entity or RuneTargeting.EntityOrSelf)
        {
            return Fail(caster, Loc.GetString("rune-cast-no-target"));
        }

        if (spell.Effects.Exists(e => e is RuneTeleportEffect { Mode: RuneTeleportMode.CasterToPoint }) && !CanBlink(caster, target))
        {
            return Fail(caster, Loc.GetString("rune-cast-blink-blocked"));
        }

        var strain = ComputeStrain(caster.Comp, composition) * (scroll ? caster.Comp.ScrollStrainScale : 1f);
        var blood = composition.BloodPrice;
        if (blood > 0f)
        {
            var paid = strain * blood;
            strain -= paid;
            var wound = new DamageSpecifier();
            wound.DamageDict[BloodDamage] = FixedPoint2.New(paid * 0.6f);
            _damageable.TryChangeDamage(caster.Owner, wound, true, origin: caster);
            _popup.PopupEntity(Loc.GetString("rune-blood-price"), caster, caster, PopupType.SmallCaution);
        }

        var before = GetStrain(caster.Comp);
        var after = before + strain;

        if (RepeatsElement(caster.Comp, composition))
            caster.Comp.ElementStreak++;
        else
            caster.Comp.ElementStreak = 0;

        caster.Comp.LastElement = composition.Element.ID;
        caster.Comp.LastSecond = composition.Second?.ID;

        SetCooldown(caster, composition.Key, spell.Cooldown, spell.Cooldown, spell.Name);
        if (!scroll)
            SpendBlood(caster, caster.Comp, composition);

        var runes = new List<RunePrototype> { composition.Form, composition.Element };
        if (composition.Second != null)
            runes.Add(composition.Second);
        runes.AddRange(composition.Modifiers);
        if (!spell.Effects.Exists(effect => effect is RuneTimeStopEffect or RuneMirrorCrowdEffect))
            Shout(caster, SlipLine(caster, Loc.GetString(spell.Name)), ComputeLoudness(runes, spell), ComputeAbsurdity(runes, spell), 7);

        var impact = ultimate ? LogImpact.High : LogImpact.Medium;
        var chain = string.Join(",", runes.Select(r => r.ID));
        var source = scroll ? " from a scroll" : "";
        if (entity is { } victim)
            _adminLog.Add(LogType.Action, impact, $"{ToPrettyString(caster):user} cast rune spell {spell.ID} ({chain}){source} on {ToPrettyString(victim):target}, strain {after:0}/{caster.Comp.MaxStrain:0}");
        else
            _adminLog.Add(LogType.Action, impact, $"{ToPrettyString(caster):user} cast rune spell {spell.ID} ({chain}){source} at {target}, strain {after:0}/{caster.Comp.MaxStrain:0}");

        if (after > caster.Comp.MaxStrain)
        {
            if (ultimate)
                StartUltimateCooldown(caster);

            SetStrain(caster, caster.Comp, caster.Comp.MaxStrain * 0.99f);
            FinishSigil(caster, composition, RuneSigilState.Fizzle);
            var element = composition.Second != null && _random.Prob(0.5f) ? composition.Second : composition.Element;
            var fatal = after > caster.Comp.MaxStrain * caster.Comp.FatalOverload && strain >= FatalMinimumStrain;
            Surge(caster, fatal ? element.FatalSurge ?? element.Surge : element.Surge);
            return true;
        }

        SetStrain(caster, caster.Comp, after);
        WarnStrain(caster, before / caster.Comp.MaxStrain, after / caster.Comp.MaxStrain);

        var active = spell.HoldCooldown ? BeginActive(caster, composition, spell) : null;
        var casterAt = _transform.GetMapCoordinates(caster);
        var ether = HasComp<Content.Server.DeadSpace.Changeling.ChangelingRunePowerComponent>(caster) ? 0.5f : 1f;
        var context = new RuneCastContext(caster, target, entity, composition, ether, ether) { Active = active };
        foreach (var effect in spell.Effects)
            Apply(context, effect);

        FinishSigil(caster, composition, RuneSigilState.Cast);
        RaiseImpact(caster, composition, spell, target, entity);
        if (active != null)
            SettleActive(caster, active);

        if (ultimate && !context.KeepUltimateReady)
            StartUltimateCooldown(caster);

        if (spell.OncePerRound && !context.KeepUltimateReady)
            _usedThisRound.Add(spell.ID);

        if (composition.Echo)
        {
            var power = caster.Comp.EchoPower * ether;
            Robust.Shared.Timing.Timer.Spawn(TimeSpan.FromSeconds(caster.Comp.EchoDelay), () =>
            {
                if (TerminatingOrDeleted(caster))
                    return;

                var point = spell.Targeting == RuneTargeting.Self ? Transform(caster).Coordinates : target;
                if (composition.Form.AutoPattern == RuneSpawnPattern.LineAtPoint)
                    point = EchoWallPoint(caster, casterAt, target);

                var echo = new RuneCastContext(caster, point, entity, composition, power, ether) { Active = active };
                foreach (var effect in spell.Effects)
                    Apply(echo, effect);
                RaiseImpact(caster, composition, spell, point, entity);
            });
        }

        return true;
    }

    private EntityCoordinates EchoWallPoint(EntityUid caster, MapCoordinates casterAt, EntityCoordinates target)
    {
        var first = _transform.ToMapCoordinates(target);
        var now = _transform.GetMapCoordinates(caster);
        if (first.MapId != now.MapId)
            return target;

        var offset = first.Position - casterAt.Position;
        var point = now.Position + offset;
        if ((point - first.Position).LengthSquared() < 0.5f)
        {
            var forward = MathF.Abs(offset.X) > MathF.Abs(offset.Y)
                ? new System.Numerics.Vector2(MathF.Sign(offset.X), 0f)
                : new System.Numerics.Vector2(0f, offset.Y == 0f ? 1f : MathF.Sign(offset.Y));
            point = first.Position + forward;
        }

        return _transform.ToCoordinates(new MapCoordinates(point, now.MapId));
    }

    private bool CanBlink(EntityUid caster, EntityCoordinates point)
    {
        if (Transform(caster).MapID != _transform.GetMapId(point))
            return false;

        return _interaction.InRangeUnobstructed(caster, point, 1000f, CollisionGroup.Opaque,
            e => e == caster || HasComp<MobStateComponent>(e) || HasComp<ItemComponent>(e));
    }

    private void StartUltimateCooldown(Entity<RuneCasterComponent> caster)
    {
        caster.Comp.UltimateReady = Timing.CurTime + TimeSpan.FromSeconds(caster.Comp.UltimateCooldown);
        Dirty(caster);
    }

    private bool IsWounded(EntityUid uid, float fraction)
    {
        if (!TryComp<DamageableComponent>(uid, out var damageable) ||
            !_thresholds.TryGetThresholdForState(uid, MobState.Critical, out var critical))
            return false;

        return damageable.TotalDamage >= critical.Value * fraction;
    }

    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        _usedThisRound.Clear();
    }

    private void WarnStrain(EntityUid caster, float before, float after)
    {
        if (before < 0.75f && after >= 0.75f)
            _popup.PopupEntity(Loc.GetString("rune-strain-high"), caster, caster, PopupType.MediumCaution);
        else if (before < 0.5f && after >= 0.5f)
            _popup.PopupEntity(Loc.GetString("rune-strain-shaking"), caster, caster, PopupType.SmallCaution);
    }

    private void Surge(Entity<RuneCasterComponent> caster, ProtoId<RuneSurgePrototype>? table = null)
    {
        if (!Proto.TryIndex(table ?? caster.Comp.Surge, out var surge) || surge.Entries.Count == 0)
            return;

        var total = surge.Entries.Sum(e => e.Weight);
        var roll = _random.NextFloat() * total;
        var entry = surge.Entries[^1];
        foreach (var candidate in surge.Entries)
        {
            roll -= candidate.Weight;
            if (roll > 0f)
                continue;

            entry = candidate;
            break;
        }

        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(caster):user} lost control of a rune spell: surge {surge.ID}, {entry.Popup}");
        _popup.PopupEntity(Loc.GetString(entry.Popup), caster, PopupType.LargeCaution);

        var context = new RuneCastContext(caster, Transform(caster).Coordinates, caster, null);
        foreach (var effect in entry.Effects)
            Apply(context, effect);
    }

    private bool WearsRobes(EntityUid uid)
    {
        var slots = _inventory.GetSlotEnumerator(uid, SlotFlags.OUTERCLOTHING | SlotFlags.HEAD);
        var any = false;
        while (slots.MoveNext(out var slot))
        {
            if (slot.ContainedEntity is not { } item || !HasComp<WizardClothesComponent>(item))
                return false;

            any = true;
        }

        return any;
    }

    private EntityUid? FindTarget(EntityUid caster, EntityCoordinates point, bool includeSelf, float radius)
    {
        if (includeSelf)
        {
            var self = _transform.GetMapCoordinates(caster);
            var at = _transform.ToMapCoordinates(point);
            if (self.MapId == at.MapId && (self.Position - at.Position).Length() < 0.6f)
                return caster;
        }

        EntityUid? best = null;
        var bestDistance = float.MaxValue;
        var map = _transform.ToMapCoordinates(point);

        foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(map, radius))
        {
            if (mob.Owner == caster)
                continue;

            var distance = (_transform.GetWorldPosition(mob) - map.Position).LengthSquared();
            if (distance >= bestDistance)
                continue;

            best = mob;
            bestDistance = distance;
        }

        return best;
    }

    private void Shout(EntityUid caster, string text, int loudness, int absurdity, int seed)
    {
        var plain = RuneIncantation.Plain(text, loudness, absurdity);
        var markup = RuneIncantation.Markup(text, loudness, absurdity, seed + _random.Next(100));
        _chat.SendIncantation(caster, plain, markup, RuneIncantation.HearingRange(loudness));
    }
}
