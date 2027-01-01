// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Actions;
using Content.Shared.DeadSpace.Necromorphs.Unitology;
using Content.Shared.DeadSpace.Necromorphs.Unitology.Components;
using Content.Server.Popups;
using Content.Shared.DeadSpace.Necromorphs.InfectionDead.Components;
using Content.Server.DeadSpace.Necromorphs.Unitology.Components;
using Content.Shared.Zombies;
using Content.Server.DeadSpace.Necromorphs.InfectionDead;
using Content.Shared.Humanoid;
using Content.Shared.DoAfter;
using Content.Shared.Tag;
using System.Linq;
using Content.Server.Mind;
using Content.Server.Chat.Systems;
using Content.Server.Decals;
using Content.Shared.Chat;
using Content.Shared.Maps;
using Content.Shared.Decals;
using Content.Shared.Mobs.Systems;
using Content.Shared.Mindshield.Components;
using Content.Server.GameTicking.Rules;
using Robust.Shared.Prototypes;
using Content.Server.Hands.Systems;
using Content.Server.DeadSpace.Necromorphs.Necroobelisk;
using Content.Server.DeadSpace.Necromorphs.Necroobelisk.Components;
using Content.Shared.DeadSpace.Necromorphs.Necroobelisk;
using Content.Shared.DeadSpace.TheCircle.Cardinal;
using Content.Shared.Implants;
using Content.Shared.Implants.Components;
using Content.Shared.Popups;
using Content.Shared.Random.Helpers;
using Robust.Shared.Containers;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Necromorphs.Unitology;

public sealed partial class UnitologyHeadSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actionsSystem = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private InfectionDeadSystem _infectionDead = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private TagSystem _tags = default!;
    [Dependency] private MindSystem _mindSystem = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private DecalSystem _decals = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private UnitologyRuleSystem _unitologyRule = default!;
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedSubdermalImplantSystem _implants = default!;
    [Dependency] private SuperNecroobeliskSystem _superObelisk = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;


    public const float DistanceRecruitmentDetermination = 2f;
    public const string CandleTag = "Candle";
    private static readonly HashSet<string> HeadImplants =
    [
        "StorageImplant",
        "DnaScramblerImplant",
        "FreedomImplant",
    ];

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<UnitologyHeadComponent, ComponentInit>(OnComponentInit);
        SubscribeLocalEvent<UnitologyHeadComponent, ComponentShutdown>(OnShutDown);
        SubscribeLocalEvent<UnitologyHeadComponent, UnitologyHeadActionEvent>(OnHeadUnitology);
        SubscribeLocalEvent<UnitologyHeadComponent, OrderToSlaveActionEvent>(OnOrder);
        SubscribeLocalEvent<UnitologyHeadComponent, SelectTargetRecruitmentEvent>(OnSelectTargetRecruitment);
        SubscribeLocalEvent<UnitologyRiteComponent, UnitologistRecruitmentDoAfterEvent>(OnRiteStopped);
        SubscribeNetworkEvent<UnitologyRiteLetterEvent>(OnRiteLetter);
        SubscribeLocalEvent<UnitologyHeadComponent, ObeliskActionEvent>(OnSummonObelisk);
        SubscribeLocalEvent<UnitologyHeadComponent, SummonUnitologyObeliskDoAfterEvent>(OnSummonObeliskDoAfter);
    }

    private void OnComponentInit(EntityUid uid, UnitologyHeadComponent component, ComponentInit args)
    {
        _actionsSystem.AddAction(uid, ref component.ActionUnitologyHeadEntity, component.ActionUnitologyHead, uid);
        _actionsSystem.AddAction(uid, ref component.ActionOrderToSlaveEntity, component.ActionOrderToSlave, uid);
        _actionsSystem.AddAction(uid, ref component.ActionSummonObeliskEntity, component.ActionSummonObelisk, uid);
    }

    private void OnShutDown(EntityUid uid, UnitologyHeadComponent component, ComponentShutdown args)
    {
        _actionsSystem.RemoveAction(uid, component.ActionUnitologyHeadEntity);
        _actionsSystem.RemoveAction(uid, component.ActionOrderToSlaveEntity);
        _actionsSystem.RemoveAction(uid, component.ActionSelectTargetRecruitmentEntity);
        _actionsSystem.RemoveAction(uid, component.ActionSummonObeliskEntity);
    }

    private void OnSummonObelisk(EntityUid uid, UnitologyHeadComponent component, ObeliskActionEvent args)
    {
        if (args.Handled)
            return;

        // The Circle's geist on its own instead lets a supermatter obelisk nearby reach 100% in any mode.
        if (TryComp<TheCircleGeistSaboteurComponent>(uid, out var saboteur) &&
            TryGetSuperObelisk(uid, saboteur.SuperObeliskRange, out var superObelisk))
        {
            var superDoAfter = new DoAfterArgs(EntityManager,
                uid,
                TimeSpan.FromSeconds(15),
                new SummonUnitologyObeliskDoAfterEvent(),
                uid,
                target: superObelisk)
            {
                BreakOnDamage = true,
                BreakOnMove = true,
                BlockDuplicate = true,
                CancelDuplicate = true,
            };

            if (_doAfter.TryStartDoAfter(superDoAfter))
                args.Handled = true;
            return;
        }

        if (!_unitologyRule.AreSummoningConditionsComplete(uid))
        {
            _popup.PopupEntity(Loc.GetString("unitology-obelisk-summon-conditions-failed"), uid, uid);
            return;
        }

        if (!_hands.TryGetActiveItem(uid, out var splinter) ||
            !TryComp<NecroobeliskSplinterComponent>(splinter, out var heldSplinter) ||
            !heldSplinter.CanSummonObelisk)
        {
            _popup.PopupEntity(Loc.GetString("unitology-obelisk-summon-no-splinter"), uid, uid);
            return;
        }

        var doAfter = new DoAfterArgs(EntityManager,
            uid,
            TimeSpan.FromSeconds(15),
            new SummonUnitologyObeliskDoAfterEvent(),
            uid,
            used: splinter)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            BreakOnHandChange = true,
            BlockDuplicate = true,
            CancelDuplicate = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return;

        args.Handled = true;
    }

    private void OnSummonObeliskDoAfter(EntityUid uid,
        UnitologyHeadComponent component,
        SummonUnitologyObeliskDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        if (args.Args.Target is { } target &&
            TryComp<SuperMatterialNecroObeliskComponent>(target, out var superObelisk))
        {
            _superObelisk.LiftActivationCap(target, superObelisk);
            args.Handled = true;
            return;
        }

        if (args.Args.Used is not { } splinter)
            return;

        if (!_unitologyRule.AreSummoningConditionsComplete(uid) ||
            !_hands.TryGetActiveItem(uid, out var activeItem) ||
            activeItem != splinter ||
            !TryComp<NecroobeliskSplinterComponent>(splinter, out var splinterComponent) ||
            !splinterComponent.CanSummonObelisk)
        {
            _popup.PopupEntity(Loc.GetString("unitology-obelisk-summon-interrupted"), uid, uid);
            return;
        }

        if (!_unitologyRule.TrySummonObelisk(uid, splinterComponent.SpawnsBlackObelisk))
            return;

        QueueDel(splinter);
        args.Handled = true;
    }

    private bool TryGetSuperObelisk(EntityUid uid, float range, out EntityUid obelisk)
    {
        obelisk = default;
        foreach (var candidate in _lookup.GetEntitiesInRange<SuperMatterialNecroObeliskComponent>(Transform(uid).Coordinates, range))
        {
            if (candidate.Comp.StateEnum == SuperMatterialNecroObeliskState.Hundred)
                continue;

            obelisk = candidate;
            return true;
        }

        return false;
    }

    private void OnSelectTargetRecruitment(EntityUid uid, UnitologyHeadComponent component, SelectTargetRecruitmentEvent args)
    {
        if (args.Handled)
            return;

        if (args.Target == uid)
            return;

        var target = args.Target;

        if (!CanRecruit(uid, target))
        {
            _popup.PopupEntity(Loc.GetString("Цель не подходит для вербовки."), uid, uid);
            return;
        }

        if (!IsRitePrepared(uid, target, component))
        {
            _popup.PopupEntity(Loc.GetString("Условия не выполнены!"), uid, uid);
            return;
        }

        var doAfter = new DoAfterArgs(EntityManager, uid, component.RiteTimeout, new UnitologistRecruitmentDoAfterEvent(), uid, target: target)
        {
            Hidden = true,
            Broadcast = false,
            BreakOnDamage = true,
            BreakOnMove = true,
            BlockDuplicate = true,
            CancelDuplicate = true,
            DuplicateCondition = DuplicateConditions.SameEvent, // one rite at a time, whoever the target is
            DistanceThreshold = 1
        };

        if (!_doAfter.TryStartDoAfter(doAfter, out var doAfterId))
            return;

        var nameEv = new TransformSpeakerNameEvent(uid, Name(uid));
        RaiseLocalEvent(uid, nameEv);

        var rite = EnsureComp<UnitologyRiteComponent>(uid);
        rite.Phrase = _random.Pick(_prototypeManager.Index(component.RitePhrases));
        rite.Speaker = nameEv.VoiceName;
        rite.Typed = 0;
        rite.Target = target;
        rite.DoAfter = doAfterId;
        rite.MinEnd = _timing.CurTime + component.RiteMinDuration;
        Dirty(uid, rite);

        args.Handled = true;
    }

    private bool CanRecruit(EntityUid uid, EntityUid target)
    {
        // The cardinal initiates only their own squad: recruiting the crew would start a second, unitologist, game rule.
        if (HasComp<CircleSquadComponent>(uid) && !HasComp<CircleSquadComponent>(target))
            return false;

        return _infectionDead.IsInfectionPossible(target)
            && HasComp<HumanoidAppearanceComponent>(target)
            && !HasComp<MindShieldComponent>(target)
            && !HasComp<UnitologyHeadComponent>(target)
            && !HasComp<UnitologyComponent>(target)
            && !HasComp<UnitologyEnslavedComponent>(target)
            && _mobState.IsAlive(target)
            && _mindSystem.TryGetMind(target, out _, out _);
    }

    /// <summary>Enough candles around the performer and a pentagram under the target.</summary>
    private bool IsRitePrepared(EntityUid uid, EntityUid target, UnitologyHeadComponent component)
    {
        var candles = _lookup.GetEntitiesInRange(_transform.GetMapCoordinates(uid), DistanceRecruitmentDetermination)
            .Count(ent => ent != uid && _tags.HasTag(ent, CandleTag));

        if (candles < component.NumberOfCandles || _turf.GetTileRef(Transform(target).Coordinates) is not { } tile)
            return false;

        return _decals.GetDecalsInRange(tile.GridUid, _turf.GetTileCenter(tile).Position, 1f)
            .Any(decal => _prototypeManager.TryIndex<DecalPrototype>(decal.Decal.Id, out var proto) && proto.Tags.Contains("uni-penctagram"));
    }

    private void OnRiteLetter(UnitologyRiteLetterEvent ev, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is { } uid)
            TypeLetter(uid, ev.Letter);
    }

    /// <summary>Adds the next letter to the words of the rite; a wrong one is ignored.</summary>
    public void TypeLetter(EntityUid uid, char letter)
    {
        if (!TryComp<UnitologyRiteComponent>(uid, out var rite)
            || rite.Typed >= rite.Phrase.Length
            || !UnitologyRite.Matches(rite.Phrase[rite.Typed], letter))
        {
            return;
        }

        rite.Typed++;
        Dirty(uid, rite);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<UnitologyRiteComponent>();
        while (query.MoveNext(out var uid, out var rite))
        {
            if (rite.Typed >= rite.Phrase.Length && _timing.CurTime >= rite.MinEnd)
                FinishRite((uid, rite));
        }
    }

    /// <summary>The do-after only guards the rite: whether it is cancelled or runs out, the words were not finished.</summary>
    private void OnRiteStopped(Entity<UnitologyRiteComponent> ent, ref UnitologistRecruitmentDoAfterEvent args)
    {
        RemComp<UnitologyRiteComponent>(ent);
        _popup.PopupEntity(Loc.GetString("unitology-rite-interrupted"), ent, ent);
    }

    private void FinishRite(Entity<UnitologyRiteComponent> ent)
    {
        var uid = ent.Owner;
        var (phrase, target, doAfter) = (ent.Comp.Phrase, ent.Comp.Target, ent.Comp.DoAfter);

        // Before the do-after, or its cancellation would report the rite as interrupted.
        RemComp<UnitologyRiteComponent>(uid);
        _doAfter.Cancel(doAfter);

        // A lot could have changed while the words were being typed.
        if (!TryComp<UnitologyHeadComponent>(uid, out var head) || !CanRecruit(uid, target) || !IsRitePrepared(uid, target, head))
        {
            _popup.PopupEntity(Loc.GetString("unitology-rite-interrupted"), uid, uid);
            return;
        }

        _chat.SendIncantation(uid, phrase, UnitologyRite.Markup(phrase), ChatSystem.VoiceRange, voiced: false);

        // Circle fighters already have their own antagonist role, the rite only gives them the faith.
        if (HasComp<CircleSquadComponent>(target))
        {
            EnsureComp<UnitologyComponent>(target);
            EnsureComp<ObeliskActivateAbilityComponent>(target);
            _popup.PopupEntity(Loc.GetString("circle-rite-initiated"), target, target, PopupType.Medium);
            return;
        }

        _unitologyRule.TryGrantUnitologyRole(target, UnitologyRuleSystem.RegularUnitologyAntagRole);
    }

    private void OnOrder(EntityUid uid, UnitologyHeadComponent component, OrderToSlaveActionEvent args)
    {
        if (args.Handled)
            return;

        if (args.Target == uid)
            return;

        var target = args.Target;

        if (!HasComp<UnitologyEnslavedComponent>(target))
        {
            _popup.PopupEntity(Loc.GetString("Цель должна быть подчинена!"), uid, uid);
            return;
        }

        if (!HasComp<StunSlaveComponent>(target))
        {
            AddComp<StunSlaveComponent>(target);
            _popup.PopupEntity(Loc.GetString("Цель парализованна."), uid, uid);
        }
        else
        {
            RemComp<StunSlaveComponent>(target);
            _popup.PopupEntity(Loc.GetString("Цель может двигаться."), uid, uid);
        }

        args.Handled = true;

    }
    private void OnHeadUnitology(EntityUid uid, UnitologyHeadComponent component, UnitologyHeadActionEvent args)
    {
        if (args.Handled)
            return;

        if (args.Target == uid)
            return;

        var target = args.Target;
        if (!IsCanTransfer(uid, target))
            return;

        args.Handled = true;

        TransferHeadImplants(uid, target);

        RemComp<UnitologyHeadComponent>(uid);

        AddComp<UnitologyHeadComponent>(target);

        if (RemComp<UnitologyPentagramRecruiterComponent>(uid))
            EnsureComp<UnitologyPentagramRecruiterComponent>(target);
    }

    private void TransferHeadImplants(EntityUid oldHead, EntityUid newHead)
    {
        if (!TryComp<ImplantedComponent>(oldHead, out var oldImplanted))
            return;

        var newImplanted = EnsureComp<ImplantedComponent>(newHead);
        var existing = newImplanted.ImplantContainer.ContainedEntities
            .Select(implant => Prototype(implant))
            .Where(proto => proto != null)
            .Select(proto => proto!.ID)
            .ToHashSet();

        foreach (var implant in oldImplanted.ImplantContainer.ContainedEntities.ToArray())
        {
            var prototype = Prototype(implant);
            if (prototype == null || !HeadImplants.Contains(prototype.ID))
                continue;

            if (existing.Contains(prototype.ID))
            {
                _implants.ForceRemove((oldHead, oldImplanted), implant);
                continue;
            }

            if (!_containers.Remove(implant, oldImplanted.ImplantContainer, force: true))
                continue;

            _containers.Insert(implant, newImplanted.ImplantContainer);
            existing.Add(prototype.ID);
        }
    }

    private bool IsCanTransfer(EntityUid uid, EntityUid target)
    {
        if (!HasComp<UnitologyComponent>(target))
        {
            _popup.PopupEntity(Loc.GetString("Цель должна быть юнитологом!"), uid, uid);
            return false;
        }

        if (HasComp<UnitologyHeadComponent>(target))
        {
            _popup.PopupEntity(Loc.GetString("Цель уже обладает вашими знаниями и положением!"), uid, uid);
            return false;
        }

        if (HasComp<UnitologyEnslavedComponent>(target))
        {
            _popup.PopupEntity(Loc.GetString("Цель не может быть порабощенным!"), uid, uid);
            return false;
        }

        if (HasComp<NecromorfComponent>(target) || HasComp<ZombieComponent>(target))
        {
            _popup.PopupEntity(Loc.GetString("Цель не может быть выбрана!"), uid, uid);
            return false;
        }

        return true;
    }
}
