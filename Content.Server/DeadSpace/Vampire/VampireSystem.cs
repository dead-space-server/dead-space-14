// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Backmen.Body.Components;
using Content.Shared.Alert;
using Content.Shared.Actions;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Vampire;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Nutrition.Prototypes;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Stealth;
using Content.Shared.Stealth.Components;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using System.Numerics;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem : EntitySystem
{
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedMindSystem _minds = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedStealthSystem _stealth = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedEntityStorageSystem _storage = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ThrowingSystem _throwing = default!;
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly EntProtoId FeedAction = "ActionVampireFeed";
    private static readonly EntProtoId Bat = "VampireBatEffect";

    public override void Initialize()
    {
        SubscribeLocalEvent<VampireComponent, VampireFeedActionEvent>(OnFeed);
        SubscribeLocalEvent<VampireComponent, VampireFeedDoAfterEvent>(OnFeedComplete);
        SubscribeLocalEvent<VampireComponent, VampireStrikeActionEvent>(OnStrike);
        SubscribeLocalEvent<VampireComponent, VampireBloodHexActionEvent>(OnHex);
        SubscribeLocalEvent<VampireComponent, VampireMendActionEvent>(OnMend);
        SubscribeLocalEvent<VampireComponent, VampireObfuscateActionEvent>(OnObfuscate);
        SubscribeLocalEvent<VampireComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<VampireComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<VampireComponent, ComponentShutdown>(OnShutdown);
        InitializePresentation();
        InitializeDisciplines();
        InitializeHavens();
        InitializeWeaknesses();
        InitializeNosferatuAppearance();
        InitializeCodex();
        InitializeRites();
        InitializeCommune();
        InitializeFamiliarControl();
        InitializeInvocations();
        InitializeBorrowedDisciplines();
        InitializeHuntingArts();
        InitializeBloodPacks();
    }

    private void OnStartup(Entity<VampireComponent> vampire, ref ComponentStartup args)
    {
        if (!HasComp<RespiratorImmunityComponent>(vampire))
        {
            EnsureComp<RespiratorImmunityComponent>(vampire);
            vampire.Comp.AddedRespirationImmunity = true;
        }

        foreach (var type in new ProtoId<SatiationTypePrototype>[] { "Hunger", "Thirst" })
        {
            if (!TryComp<SatiationComponent>(vampire, out var needs) || needs.GetOrNull(type) is not { } need ||
                _satiation.GetValueOrNull((vampire.Owner, needs), type) is not { } value)
                continue;

            vampire.Comp.FormerSatiation.Add(type, (need, value));
            _satiation.RemoveSatiationType(vampire.Owner, type);
        }

        AllowHolyDamage(vampire);
        RefreshCombatState(vampire);
        _speed.RefreshMovementSpeedModifiers(vampire);
        RefreshVitals(vampire);
    }

    private void RefreshVitals(Entity<VampireComponent> vampire)
    {
        var vitals = EnsureComp<VampireVitalsComponent>(vampire);
        vitals.Blood = vampire.Comp.Blood;
        vitals.Insight = vampire.Comp.Insight;
        Dirty(vampire, vitals);
        foreach (var action in vampire.Comp.Learned.Values)
        {
            if (action is { } uid)
                RefreshBloodCost(vampire, uid);
        }
        _alerts.ShowAlert(vampire.Owner, VampireVitalsComponent.ReserveAlert);
        _alerts.ShowAlert(vampire.Owner, VampireVitalsComponent.StudyAlert);
    }

    private void OnShutdown(Entity<VampireComponent> vampire, ref ComponentShutdown args)
    {
        _alerts.ClearAlert(vampire.Owner, VampireVitalsComponent.ReserveAlert);
        _alerts.ClearAlert(vampire.Owner, VampireVitalsComponent.StudyAlert);
        EndDomination(vampire);
        if (vampire.Comp.Familiar is { } familiar && !_mobs.IsDead(familiar))
            QueueDel(familiar);
        if (vampire.Comp.ReturnSigil is { } sigil)
            QueueDel(sigil);
        _actions.RemoveAction(vampire.Owner, vampire.Comp.FamiliarControl);
        if (!TerminatingOrDeleted(vampire))
        {
            if (TryComp<SatiationComponent>(vampire, out var needs))
            {
                foreach (var (type, (need, value)) in vampire.Comp.FormerSatiation)
                {
                    _satiation.AddSatiation((vampire.Owner, needs), type, need);
                    _satiation.SetValue((vampire.Owner, needs), type, value);
                }
            }

            _speed.RefreshMovementSpeedModifiers(vampire);
            RefreshHavenPressure(vampire);
            _status.TryRemoveStatusEffect(vampire, Starvation);
            _status.TryRemoveStatusEffect(vampire, HolySlow);
            _status.TryRemoveStatusEffect(vampire, BrokenMasquerade);
            _bloodstream.SetNaturalBloodlossRecoveryBlocked(vampire.Owner, false);
            vampire.Comp.HolyBlurUntil = null;
            _blur.UpdateBlurMagnitude(vampire.Owner);
            RemComp<VampireVitalsComponent>(vampire);
            RemComp<VampireCombatComponent>(vampire);
            RemComp<VampireHuntComponent>(vampire);
            if (TryComp<VampireAwakeningComponent>(vampire, out var awakening))
                EndAwakening((vampire.Owner, awakening));
            EndRest(vampire);
            if (vampire.Comp.AddedRespirationImmunity)
                RemComp<RespiratorImmunityComponent>(vampire);
        }

        _actions.RemoveAction(vampire.Owner, vampire.Comp.Feed);
        _actions.RemoveAction(vampire.Owner, vampire.Comp.CommuneReply);
        _actions.RemoveAction(vampire.Owner, vampire.Comp.Codex);
        if (vampire.Comp.Codex != null && HasComp<UserInterfaceComponent>(vampire))
            _codexUi.CloseUi(vampire.Owner, VampireCodexKey.Key, vampire.Owner);
        foreach (var action in vampire.Comp.Learned.Values)
        {
            if (action is { } uid)
                _actions.RemoveAction(vampire.Owner, uid);
        }
        RestoreNosferatuAppearance(vampire);
        Reveal(vampire);
        foreach (var ward in vampire.Comp.ActiveWards)
            QueueDel(ward);
    }

    private void OnExamined(Entity<VampireComponent> vampire, ref ExaminedEvent args)
    {
        if (args.Examiner == vampire.Owner && vampire.Comp.Profile != null)
        {
            args.PushText(Loc.GetString("vampire-blood-reserve", ("blood", vampire.Comp.Blood),
                ("max", vampire.Comp.BloodCapacity)));
        }
        else if (vampire.Comp.Profile != null && vampire.Comp.Clan == VampireClan.Nosferatu)
            args.PushText(Loc.GetString("vampire-nosferatu-examine"));
    }

    private const float BiteRange = 0.25f;

    private bool CanFeed(EntityUid vampire, EntityUid target, DonorBlood donorBlood, out int amount, float range = BiteRange)
    {
        amount = 0;
        if (donorBlood is not (DonorBlood.Compatible or DonorBlood.Acidic) ||
            vampire == target || HasComp<VampireComponent>(target) ||
            _mobs.IsDead(target) ||
            !TryComp<BloodstreamComponent>(target, out var blood) || !blood.AllowBloodLevelModification ||
            !_interaction.InRangeUnobstructed(vampire, target, range: range))
            return false;

        var fraction = _bloodstream.GetBloodLevel((target, blood));
        var person = HasComp<HumanoidAppearanceComponent>(target);
        amount = Math.Min(54, (blood.BloodReferenceSolution.Volume * (fraction - (person ? 0.35f : 0f))).Int());
        return amount > 0;
    }

    private void OnFeed(Entity<VampireComponent> vampire, ref VampireFeedActionEvent args)
    {
        if (args.Handled || vampire.Comp.Profile is null || !_mobs.IsAlive(vampire) ||
            vampire.Comp.DominatedTarget != null || HasComp<VampireAwakeningComponent>(vampire) ||
            FeedingBlocked(vampire))
            return;

        if (TryStartDrinkingBloodPack(vampire, args.Target))
        {
            args.Handled = true;
            return;
        }

        if (_vampireTags.HasTag(args.Target, BloodPackTag) || _mobs.IsDead(args.Target) ||
            !_interaction.InRangeUnobstructed(vampire.Owner, args.Target, range: BiteRange))
            return;

        var donorBlood = GetDonorBlood(args.Target);
        if (donorBlood is DonorBlood.Unusable or DonorBlood.Bark)
        {
            var message = donorBlood == DonorBlood.Bark ? "vampire-feed-bark" : "vampire-feed-no-blood";
            _popup.PopupEntity(Loc.GetString(message), vampire, vampire);
            return;
        }

        if (!CanFeed(vampire, args.Target, donorBlood, out _) || BiteBlocked(vampire, args.Target))
            return;

        var doAfter = new DoAfterArgs(EntityManager, vampire, TimeSpan.FromSeconds(2),
            new VampireFeedDoAfterEvent(), vampire, target: args.Target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            DistanceThreshold = BiteRange,
        };
        args.Handled = _doAfter.TryStartDoAfter(doAfter);
        if (args.Handled)
        {
            Reveal(vampire);
            _popup.PopupEntity(Loc.GetString("vampire-feed-warning"), args.Target, args.Target, PopupType.MediumCaution);
        }
    }

    private void OnFeedComplete(Entity<VampireComponent> vampire, ref VampireFeedDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || vampire.Comp.Profile is not { } profile || args.Target is not { } target ||
            !_mobs.IsAlive(vampire) || FeedingBlocked(vampire, silent: true))
            return;

        var donorBlood = GetDonorBlood(target);
        if (!CanFeed(vampire, target, donorBlood, out var amount) || BiteBlocked(vampire, target) ||
            !TryComp<BloodstreamComponent>(target, out var bloodstream) ||
            !_solutions.TryGetSolution(target, bloodstream.BloodSolutionName, out var bloodEntity, out var blood))
            return;

        var person = HasComp<HumanoidAppearanceComponent>(target);
        amount = Math.Min(amount, person ? (args.Sips % 2 == 0 ? 15 : 12) : 2);
        var drained = FixedPoint2.Zero;
        foreach (var sample in blood.Contents.ToArray())
        {
            var bloodReagent = false;
            foreach (var (reagent, _) in bloodstream.BloodReferenceSolution.Contents)
            {
                if (reagent.Prototype == sample.Reagent.Prototype)
                {
                    bloodReagent = true;
                    break;
                }
            }

            if (!bloodReagent)
                continue;

            drained += blood.RemoveReagent(sample.Reagent, amount - drained);
            if (drained >= amount)
                break;
        }

        if (drained == FixedPoint2.Zero)
            return;

        _solutions.UpdateChemicals(bloodEntity.Value);
        if (donorBlood == DonorBlood.Acidic)
        {
            _damage.TryChangeDamage(vampire.Owner, new DamageSpecifier { DamageDict = { ["Poison"] = drained * 4 } },
                ignoreResistances: true, origin: target);
            _vampireAudio.PlayPvs(SiphonSound, target);
            Witness(vampire);
            _popup.PopupEntity(Loc.GetString("vampire-feed-acidic"), vampire, vampire, PopupType.MediumCaution);
            _popup.PopupEntity(Loc.GetString("vampire-feed-victim"), target, target, PopupType.MediumCaution);
            args.Handled = true;
            args.Repeat = false;
            return;
        }

        var hasMind = _minds.TryGetMind(target, out var mind, out _);
        var donor = hasMind ? mind : target;
        if (person && hasMind && !vampire.Comp.Honk && _vampireJobs.MindHasJobWithId(mind, "Clown"))
        {
            vampire.Comp.Honk = true;
            _popup.PopupEntity(Loc.GetString("vampire-honk-unlocked"), vampire, vampire);
        }

        var consumed = drained.Int();
        if (person)
        {
            var donated = vampire.Comp.DonorInsight.GetValueOrDefault(donor);
            var total = Math.Min(162, donated + consumed);
            vampire.Comp.DonorInsight[donor] = total;
            vampire.Comp.Insight += vampire.Comp.ScaleWhole(DonorReward(total / 3)) -
                vampire.Comp.ScaleWhole(DonorReward(donated / 3));
        }
        vampire.Comp.HumanBloodDrunk += person ? drained : FixedPoint2.Zero;
        RestoreAfterFeeding(vampire, person ? consumed / 3 : consumed);
        _bloodstream.TryModifyBloodLevel(vampire.Owner, drained);
        ChangeBlood(vampire, Math.Max(0, ScaleFeedReserve(vampire.Comp, person ? consumed / 3f * profile.FeedMultiplier : consumed / 2f)));
        if (person)
        {
            vampire.Comp.LastFedTarget = target;
            vampire.Comp.BindingExpires = _timing.CurTime + TimeSpan.FromSeconds(90 * vampire.Comp.PowerMultiplier);
        }

        _popup.PopupEntity(Loc.GetString("vampire-feed-ounces", ("amount", drained.Float())), vampire, vampire);
        _vampireAudio.PlayPvs(SiphonSound, target);
        if (args.Sips == 0)
        {
            if (person)
                Witness(vampire);
            _popup.PopupEntity(Loc.GetString("vampire-feed-victim"), target, target, PopupType.MediumCaution);
        }

        args.Sips++;
        args.Repeat = args.Sips < 4;
        args.Handled = true;
    }

    private static int ScaleFeedReserve(VampireComponent vampire, float amount) =>
        vampire.MidroundElder ? (int) MathF.Round(amount * vampire.PowerMultiplier, MidpointRounding.AwayFromZero) : (int) amount;

    private static int DonorReward(int volume) =>
        Math.Min(volume, 18) + Math.Clamp(volume - 18, 0, 18) / 2 + Math.Clamp(volume - 36, 0, 18) / 4;

    private void OnMend(Entity<VampireComponent> vampire, ref VampireMendActionEvent args)
    {
        const int cost = 14;
        if (args.Handled || !CanSpend(vampire, cost))
            return;

        if (!Mend(vampire, 10 * vampire.Comp.PowerMultiplier))
            return;

        PlayMagic(VampireEffect.Heal, Transform(vampire).Coordinates);
        ChangeBlood(vampire, -cost);
        args.Handled = true;
    }

    private void OnStrike(Entity<VampireComponent> vampire, ref VampireStrikeActionEvent args)
    {
        const int cost = 10;
        if (args.Handled || vampire.Comp.Clan != VampireClan.Brujah || args.Target == vampire.Owner ||
            !_interaction.InRangeUnobstructed(vampire.Owner, args.Target, range: 1.5f * vampire.Comp.PowerMultiplier) ||
            !_mobs.IsAlive(args.Target) || !CanSpend(vampire, cost))
            return;

        var marked = vampire.Comp.BrandedTarget == args.Target && vampire.Comp.BrandExpires > _timing.CurTime;
        var change = new DamageSpecifier { DamageDict = { ["Blunt"] = (marked ? 40 : 28) * vampire.Comp.PowerMultiplier } };
        if (!_damage.TryChangeDamage(args.Target, change, origin: vampire.Owner))
            return;

        if (marked)
            vampire.Comp.BrandedTarget = null;

        _stun.TryKnockdown(args.Target, TimeSpan.FromSeconds(2 * vampire.Comp.PowerMultiplier), drop: false);
        PlayMagic(VampireEffect.Damage, Transform(args.Target).Coordinates);
        Witness(vampire);
        ChangeBlood(vampire, -cost);
        args.Handled = true;
    }

    private void OnHex(Entity<VampireComponent> vampire, ref VampireBloodHexActionEvent args)
    {
        var cost = RitualCost(vampire.Comp, 18);
        var empowered = vampire.Comp.Learned.ContainsKey(HexRank);
        if (args.Handled || vampire.Comp.Clan != VampireClan.Tremere || args.Target == vampire.Owner ||
            !_interaction.InRangeUnobstructed(vampire.Owner, args.Target, range: 5f * vampire.Comp.PowerMultiplier) ||
            !_mobs.IsAlive(args.Target) || !CheckBloodSpellTarget(vampire, args.Target) ||
            !CanSpend(vampire, cost) || !_bloodstream.TryModifyBloodLevel(args.Target, -vampire.Comp.ScaleWhole(empowered ? 18 : 12)))
            return;

        PlayMagic(VampireEffect.Mark, Transform(args.Target).Coordinates);
        _damage.TryChangeDamage(args.Target, new DamageSpecifier { DamageDict = { ["Piercing"] = 12 * vampire.Comp.PowerMultiplier } },
            origin: vampire.Owner);
        if (vampire.Comp.BrandedTarget == args.Target && _timing.CurTime < vampire.Comp.BrandExpires)
        {
            vampire.Comp.BrandedTarget = null;
            _stun.TryKnockdown(args.Target, TimeSpan.FromSeconds((empowered ? 3 : 2) * vampire.Comp.PowerMultiplier), drop: false);
        }
        Witness(vampire);
        ChangeBlood(vampire, -cost);
        args.Handled = true;
    }

    private void OnObfuscate(Entity<VampireComponent> vampire, ref VampireObfuscateActionEvent args)
    {
        const int cost = 15;
        if (args.Handled || vampire.Comp.Clan != VampireClan.Nosferatu ||
            HasComp<StealthComponent>(vampire) || !CanSpend(vampire, cost))
            return;

        var stealth = AddComp<StealthComponent>(vampire);
        _stealth.SetVisibility(vampire, -0.85f, stealth);
        vampire.Comp.InShadow = IsInShadow(Transform(vampire).Coordinates);
        var seconds = vampire.Comp.InShadow ? (vampire.Comp.Learned.ContainsKey(CloakRank) ? 9 : 6) : 2;
        vampire.Comp.UncloakAt = _timing.CurTime + TimeSpan.FromSeconds(seconds * vampire.Comp.PowerMultiplier);
        PlayMagic(VampireEffect.Cloak, Transform(vampire).Coordinates);
        ChangeBlood(vampire, -cost);
        args.Handled = true;
    }

    private bool CanSpend(Entity<VampireComponent> vampire, int cost)
    {
        if (vampire.Comp.Profile == null || !_mobs.IsAlive(vampire) ||
            vampire.Comp.DominatedTarget != null || HasComp<VampireAwakeningComponent>(vampire))
            return false;

        if (vampire.Comp.Blood >= cost)
            return true;

        PlayDryCast(vampire);
        _popup.PopupEntity(Loc.GetString("vampire-blood-insufficient"), vampire, vampire);
        return false;
    }

    private void ScatterBats(EntityCoordinates position, int count, float angleOffset = 0f, float startRadius = 0.2f)
    {
        for (var i = 0; i < count; i++)
        {
            var direction = Angle.FromDegrees(i * (360f / count) + angleOffset).ToVec();
            var effect = SpawnAtPosition(Bat, position.Offset(direction * startRadius));
            Comp<VampireFlightEffectComponent>(effect).Velocity = direction * (1.5f + i % 3 * 0.45f);
        }
    }

    public override void Update(float frameTime)
    {
        var vampires = EntityQueryEnumerator<VampireComponent>();
        while (vampires.MoveNext(out var uid, out var vampire))
        {
            UpdateDomination((uid, vampire));
            UpdateGreaterRites((uid, vampire));
            UpdateFamiliarControl((uid, vampire));

            if (vampire.EmergeAt is { } emergeAt && _timing.CurTime >= emergeAt)
            {
                vampire.EmergeAt = null;
                if (vampire.Coffin is { } coffin && Exists(coffin))
                    StartAwakening(uid, coffin);
            }

            if (vampire.UncloakAt is { } uncloakAt && (_timing.CurTime >= uncloakAt || _mobs.IsDead(uid)))
                Reveal((uid, vampire));

            if (vampire.Profile is not null && _mobs.IsAlive(uid))
            {
                UpdateClanProgress((uid, vampire));
                UpdateShadow((uid, vampire));
                UpdateBloodAndRest((uid, vampire));
                UpdateWeaknesses((uid, vampire));
            }
            else if (vampire.RestEnds != null)
                EndRest((uid, vampire));

            RefreshCombatState((uid, vampire));

            if (TryComp<VampireHuntComponent>(uid, out var hunt))
                UpdateHunt(uid, hunt);
        }

        var awakenings = EntityQueryEnumerator<VampireAwakeningComponent>();
        while (awakenings.MoveNext(out var uid, out var awakening))
            AdvanceAwakening((uid, awakening));

        var effects = EntityQueryEnumerator<VampireFlightEffectComponent, TransformComponent>();
        while (effects.MoveNext(out var uid, out var flight, out var xform))
        {
            if (!xform.ParentUid.IsValid())
                continue;

            var sideways = new Vector2(-flight.Velocity.Y, flight.Velocity.X);
            var sway = 0.18f * MathF.Sin(flight.Age * 17f);
            flight.Age += frameTime;
            _transform.SetCoordinates(uid, xform.Coordinates.Offset((flight.Velocity + sideways * sway) * frameTime));
        }

        UpdateHuntingArts(frameTime);
        UpdateBorrowedDisciplines();
        UpdateWards();
        UpdateDousedLights();
    }
}
