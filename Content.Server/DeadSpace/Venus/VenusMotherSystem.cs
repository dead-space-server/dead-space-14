// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Antag;
using Content.Server.Body.Components;
using Content.Server.Mind;
using Content.Server.Roles;
using Content.Shared.Actions;
using Content.Shared.Botany.Components;
using Content.Shared.Botany.Events;
using Content.Shared.Botany.Items.Systems;
using Content.Shared.Botany.Systems;
using Content.Shared.Burial.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Venus;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Mindshield.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Atmos.Rotting;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Venus;

[RegisterComponent]
public sealed partial class VenusAllegianceComponent : Component
{
    public EntityUid Mother;
    public VenusGift? Gift;
    public int Reservoir;
}

[RegisterComponent]
public sealed partial class VenusLifeComponent : Component
{
    public string? OriginalName;
    public string? OriginalDescription;
    public EntityUid? Bed;
    public EntityUid? Captive;
    public TimeSpan DigestAt;
    public TimeSpan ClosedUntil;
    public TimeSpan NextTick;
    public TimeSpan NextFeed;
    public bool Dead;
    public bool Awakened;
    public int ParentLine;
    public int SecondLine;
    public bool Inherited(int line) => ParentLine == line || SecondLine == line;
    public TimeSpan BloomEnd;
    public TimeSpan SummerEnd;
    public TimeSpan WinterEnd;
    public TimeSpan DeafUntil;
    public TimeSpan NextSpines;
    public TimeSpan NextSample;
    public TimeSpan NextSense;
    public TimeSpan NextScent;
    public int Tubers;
    public Dictionary<EntityUid, System.Numerics.Vector2> Positions = new();
    public readonly HashSet<VenusGraft> Grafts = new();
    public readonly Dictionary<VenusSkill, EntityUid> Actions = new();
    public readonly Dictionary<EntityUid, EntityUid> Gardeners = new();
}

public sealed partial class VenusMotherSystem : EntitySystem
{
    [Dependency] private Content.Shared.Administration.Logs.ISharedAdminLogManager _logs = default!;
    [Dependency] private SharedStackSystem _stacks = default!;
    [Dependency] private SharedVenusSystem _shared = default!;
    [Dependency] private IGameTiming _time = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private Content.Shared.Item.SharedItemSystem _potItems = default!;
    [Dependency] private Robust.Shared.Prototypes.IPrototypeManager _potPrototypes = default!;
    [Dependency] private MetaDataSystem _potMeta = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedInteractionSystem _reach = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private PlantTraySystem _trays = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private IngestionSystem _ingestion = default!;
    [Dependency] private MindSystem _minds = default!;
    [Dependency] private RoleSystem _roles = default!;
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private SharedRottingSystem _rot = default!;

    public override void Initialize()
    {
        base.Initialize();
        InitializeEcology();
        SubscribeLocalEvent<MindShieldComponent, ComponentAdd>(OnShield);
        SubscribeLocalEvent<VenusAllegianceComponent, MindGotAddedEvent>(OnBodyChanged);
        SubscribeLocalEvent<VenusAllegianceComponent, MindGotRemovedEvent>(OnBodyLeft);
        SubscribeLocalEvent<VenusAllegianceComponent, EntityTerminatingEvent>(OnGardenerDeleted);
        SubscribeLocalEvent<VenusMotherComponent, MindAddedMessage>(OnMind);
        SubscribeLocalEvent<VenusMotherComponent, MobStateChangedEvent>(OnState);
        SubscribeLocalEvent<VenusMotherComponent, EntityTerminatingEvent>(OnTerminating);
        SubscribeLocalEvent<VenusMotherComponent, ExaminedEvent>(OnInspect);
        SubscribeLocalEvent<VenusMotherComponent, InteractUsingEvent>(OnUse);
        SubscribeLocalEvent<VenusMotherComponent, AfterInteractEvent>(OnTransplant);
        SubscribeLocalEvent<VenusBedComponent, TrayShovelAttemptEvent>(OnShovel, before: [typeof(BotanyShovelSystem)]);
        SubscribeLocalEvent<VenusMotherComponent, VenusInstantEvent>(OnInstant);
        SubscribeLocalEvent<VenusMotherComponent, VenusTargetEvent>(OnTarget);
        SubscribeLocalEvent<VenusMotherComponent, VenusGroundEvent>(OnGround);
        SubscribeLocalEvent<VenusMotherComponent, DamageModifyEvent>(OnDamage);
        SubscribeLocalEvent<VenusMotherComponent, ContainerIsRemovingAttemptEvent>(OnEscape);
        SubscribeLocalEvent<VenusMotherComponent, Content.Shared.Verbs.GetVerbsEvent<Content.Shared.Verbs.AlternativeVerb>>(RescueVerb);
    }

    internal EntityUid Awaken(EntityUid tray, EntityUid source)
    {
        var uid = SpawnAtPosition("MobVenusMother", Transform(tray).Coordinates);
        var life = Comp<VenusLifeComponent>(uid);
        StartFamily(uid);
        if (TryComp<GeneticCropComponent>(source, out var crop))
        {
            life.ParentLine = crop.Line;
            life.SecondLine = crop.Secondary;
        }
        var mother = Comp<VenusMotherComponent>(uid);
        Plant((uid, mother), life, tray);
        Grant(uid, life, VenusSkill.Evolve, VenusSkill.Pollen, VenusSkill.Drink, VenusSkill.Nectar, VenusSkill.Thorn);
        return uid;
    }

    private void OnMind(Entity<VenusMotherComponent> ent, ref MindAddedMessage args)
    {
        var life = Comp<VenusLifeComponent>(ent);
        life.Awakened = true;
        life.NextTick = _time.CurTime + TimeSpan.FromSeconds(4);
        Tell(ent, "venus-welcome");
        AssignLegacy(args.Mind, ent.Owner);
    }

    private void Tell(EntityUid target, string key) =>
        _antag.SendBriefing(target, Loc.GetString(key), Color.FromHex("#B7E989"), null);

    private EntityUid? AddButton(EntityUid actor, VenusSkill skill) =>
        _actions.AddAction(actor, "ActionVenus" + skill);

    private void Grant(EntityUid owner, VenusLifeComponent life, params VenusSkill[] skills)
    {
        foreach (var skill in skills)
        {
            if (!life.Actions.ContainsKey(skill) && AddButton(owner, skill) is { } id)
                life.Actions[skill] = id;
        }
    }

    private void Remove(EntityUid owner, VenusLifeComponent life, params VenusSkill[] skills)
    {
        foreach (var skill in skills)
        {
            if (life.Actions.Remove(skill, out var id))
                _actions.RemoveAction(owner, id);
        }
    }

    private void Plant(Entity<VenusMotherComponent> ent, VenusLifeComponent life, EntityUid bed)
    {
        RevealPot(ent, life);
        _transform.SetCoordinates(ent.Owner, Transform(bed).Coordinates);
        _transform.AnchorEntity(ent.Owner);
        life.Bed = bed;
        ent.Comp.Planted = true;
        EnsureComp<VenusBedComponent>(bed).Occupant = ent.Owner;
        EnsureComp<VenusRootedComponent>(ent.Owner);
        RemComp<ItemComponent>(ent.Owner);
        Dirty(ent);
    }

    private void Detach(Entity<VenusMotherComponent> ent, VenusLifeComponent life)
    {
        if (life.Bed is { } bed && !TerminatingOrDeleted(bed))
            RemComp<VenusBedComponent>(bed);
        life.Bed = null;
        ent.Comp.Planted = false;
        if (!TerminatingOrDeleted(ent.Owner))
        {
            _transform.Unanchor(ent.Owner);
            Dirty(ent);
        }
    }

    private void OnShovel(Entity<VenusBedComponent> ent, ref TrayShovelAttemptEvent args)
    {
        args.Cancel();
        if (ent.Comp.Occupant is { } uid && TryComp<VenusMotherComponent>(uid, out var mother))
            Uproot((uid, mother), args.User);
    }

    private void Uproot(Entity<VenusMotherComponent> ent, EntityUid user)
    {
        if (ent.Comp.Stage != 2 || !ent.Comp.Planted || ent.Comp.Full || !_mobs.IsAlive(ent))
        {
            _popup.PopupEntity(Loc.GetString("venus-cannot-move"), ent.Owner, user);
            return;
        }

        Detach(ent, Comp<VenusLifeComponent>(ent));
        EnsureComp<ItemComponent>(ent.Owner);
        _hands.TryPickupAnyHand(user, ent.Owner);
        _popup.PopupEntity(Loc.GetString("venus-loose"), ent.Owner);
    }

    private void OnTransplant(Entity<VenusMotherComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target ||
            ent.Comp.Stage >= 3 || ent.Comp.Planted || !_mobs.IsAlive(ent) ||
            !HasComp<PlantTrayComponent>(target) || HasComp<VenusBedComponent>(target) ||
            _trays.TryGetPlant(target, out _) || !_hands.TryDrop(args.User, ent.Owner))
            return;

        Plant(ent, Comp<VenusLifeComponent>(ent), target);
        args.Handled = true;
    }

    private void OnUse(Entity<VenusMotherComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !_mobs.IsAlive(ent) || EntityManager.IsQueuedForDeletion(args.Used))
            return;
        if (ent.Comp.Potted)
            return;
        if (Tend(ent, args.User, args.Used))
        {
            args.Handled = true;
            return;
        }
        if (HasComp<ShovelComponent>(args.Used))
        {
            Uproot(ent, args.User);
            args.Handled = true;
            return;
        }
        if (TryRescue(ent, args.User, args.Used) || Water(ent, args.Used))
        {
            args.Handled = true;
            return;
        }
        var life = Comp<VenusLifeComponent>(ent);
        if (_ingestion.GetEdibleType(args.Used) != IngestionSystem.Food || _rot.IsRotten(args.Used) ||
            HasComp<VenusFruitComponent>(args.Used) || ent.Comp.Food >= 100 || life.NextFeed > _time.CurTime)
            return;
        if (TryComp<StackComponent>(args.Used, out var stack))
        {
            if (!_stacks.TryUse((args.Used, stack), 1))
                return;
        }
        else
            QueueDel(args.Used);

        life.NextFeed = _time.CurTime + TimeSpan.FromSeconds(4);
        ent.Comp.Food = Math.Min(100, ent.Comp.Food + (life.Inherited(11) ? 16 : 10));
        Dirty(ent);
        args.Handled = true;
        _popup.PopupEntity(Loc.GetString("venus-fed"), ent.Owner);
    }

    private void OnInspect(Entity<VenusMotherComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || ent.Comp.Potted)
            return;
        args.PushText(ent.Comp.Status());
        DescribeGarden(ent, ref args);
        var life = Comp<VenusLifeComponent>(ent);
        if (life.Captive != null)
            args.PushText(Loc.GetString("venus-rescue", ("seconds", SecondsLeft(life))));
    }

    internal bool Grow(Entity<VenusMotherComponent> ent, VenusLifeComponent life)
    {
        var m = ent.Comp;
        if (m.Stage == 2 && m.Crown != 1 && life.Gardeners.Count > 2)
        {
            _popup.PopupEntity(Loc.GetString("venus-needs-crown"), ent.Owner, ent.Owner);
            return false;
        }
        if (!m.Ready || !_mobs.IsAlive(ent) || !InBed(ent.Owner, life))
        {
            _popup.PopupEntity(m.Status(), ent.Owner, ent.Owner);
            return false;
        }
        m.Water -= m.NeedWater / 2;
        m.Food -= m.NeedFood;
        m.Stage++;
        if (m.Stage == 2)
        {
            Grant(ent, life, VenusSkill.Grasp, VenusSkill.Swallow, VenusSkill.Fold, VenusSkill.Snare,
                VenusSkill.Fruit, VenusSkill.Crown, VenusSkill.Maw, VenusSkill.Root, VenusSkill.Vine,
                VenusSkill.Flavour, VenusSkill.Gift, VenusSkill.Offer, VenusSkill.Disguise);
        }
        else
        {
            Detach(ent, life);
            RemComp<VenusRootedComponent>(ent);
            Remove(ent, life, VenusSkill.Crown, VenusSkill.Maw, VenusSkill.Root, VenusSkill.Vine, VenusSkill.Drink, VenusSkill.Disguise);
            Grant(ent, life, VenusSkill.Lash, VenusSkill.Leap, VenusSkill.Anchor, VenusSkill.Spray, VenusSkill.Seed,
                VenusSkill.Season, VenusSkill.Bloom);
        }

        _appearance.SetData(ent.Owner, VenusVisual.Stage, m.Stage);
        Dirty(ent);
        _popup.PopupEntity(Loc.GetString(m.Stage == 2 ? "venus-bloom" : "venus-walk"), ent.Owner);
        return true;
    }

    private bool InBed(EntityUid owner, VenusLifeComponent life) =>
        life.Bed is { } bed && !TerminatingOrDeleted(bed) &&
        CompOrNull<VenusBedComponent>(bed)?.Occupant == owner && _transform.InRange(owner, bed, 0.8f);

    private void OnState(Entity<VenusMotherComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Dead)
            Finish(ent);
    }

    private void OnTerminating(Entity<VenusMotherComponent> ent, ref EntityTerminatingEvent args) => Finish(ent);

    private void Finish(Entity<VenusMotherComponent> ent)
    {
        if (!TryComp<VenusLifeComponent>(ent, out var life) || life.Dead)
            return;

        life.Dead = true;
        RevealPot(ent, life);
        EndBloom(ent, life);
        RememberGardeners(life);
        Release(ent, life);
        Detach(ent, life);
        foreach (var mind in life.Gardeners.Keys.ToArray())
            Free(life, mind);
    }

    private bool Recruit(Entity<VenusMotherComponent> ent, VenusLifeComponent life, EntityUid target)
    {
        if (!HasComp<RespiratorComponent>(target) ||
            !_minds.TryGetMind(target, out var mind, out var owner) || owner.OwnedEntity != target ||
            life.Gardeners.ContainsKey(mind) || life.Gardeners.Count >= (ent.Comp.Crown == 1 ? 3 : 2))
            return false;

        EnsureComp<VenusAllegianceComponent>(mind).Mother = ent;
        Bind(life, mind, ent.Owner, target);
        _roles.MindAddRole(mind, "MindRoleVenusServant", owner);
        _logs.Add(Content.Shared.Database.LogType.Action, Content.Shared.Database.LogImpact.High,
            $"{ToPrettyString(ent.Owner)} recruited {ToPrettyString(target)} with pollen");
        Tell(target, "venus-pledge");
        _popup.PopupEntity(Loc.GetString("venus-recruited"), ent.Owner, ent.Owner);
        return true;
    }

    private void Free(VenusLifeComponent life, EntityUid mind)
    {
        if (!life.Gardeners.Remove(mind, out var old))
            return;
        if (!TerminatingOrDeleted(old) && CompOrNull<VenusServantComponent>(old)?.Mind == mind)
            RemComp<VenusServantComponent>(old);
        if (!TryComp<MindComponent>(mind, out var person) || TerminatingOrDeleted(mind))
            return;
        RemComp<VenusAllegianceComponent>(mind);
        _roles.MindRemoveRole((mind, person), "MindRoleVenusServant");
        if (person.OwnedEntity is { } body && !TerminatingOrDeleted(body))
            Tell(body, "venus-free");
    }

    private void OnShield(Entity<MindShieldComponent> ent, ref ComponentAdd args)
    {
        if (TryComp<VenusServantComponent>(ent, out var link) &&
            TryComp<VenusLifeComponent>(link.Mother, out var life))
            Free(life, link.Mind);
    }

    private void Bind(VenusLifeComponent life, EntityUid mind, EntityUid mother, EntityUid body)
    {
        life.Gardeners[mind] = body;
        var link = EnsureComp<VenusServantComponent>(body);
        link.Mind = mind;
        link.Mother = mother;
        if (TryComp<VenusAllegianceComponent>(mind, out var loyalty) && loyalty.Gift is { } gift)
            ApplyGift(body, link, gift);
    }

    private void OnBodyChanged(Entity<VenusAllegianceComponent> ent, ref MindGotAddedEvent args)
    {
        if (!TryComp<VenusLifeComponent>(ent.Comp.Mother, out var life))
            return;

        if (HasComp<MindShieldComponent>(args.Container.Owner))
            Free(life, ent.Owner);
        else
            Bind(life, ent.Owner, ent.Comp.Mother, args.Container.Owner);
    }

    private void OnBodyLeft(Entity<VenusAllegianceComponent> ent, ref MindGotRemovedEvent args)
    {
        if (!TerminatingOrDeleted(args.Container.Owner))
            RemComp<VenusServantComponent>(args.Container.Owner);
    }

    private void OnGardenerDeleted(Entity<VenusAllegianceComponent> ent, ref EntityTerminatingEvent args)
    {
        if (TryComp<VenusLifeComponent>(ent.Comp.Mother, out var life))
            Free(life, ent.Owner);
    }

    private void Nourish(Entity<VenusMotherComponent> ent, VenusLifeComponent life)
    {
        var m = ent.Comp;
        if (m.Planted && !InBed(ent, life))
        {
            Detach(ent, life);
            EnsureComp<ItemComponent>(ent);
        }

        if (life.Bed is { } bed && TryComp<PlantTrayComponent>(bed, out var tray))
        {
            var water = Math.Min(100 - m.Water, Math.Min(4, (int) tray.WaterLevel));
            var food = Math.Min(100 - m.Food, Math.Min(2, (int) tray.NutritionLevel));
            if (water > 0)
            {
                _trays.AdjustWater((bed, tray), -water);
                m.Water = Math.Min(100, m.Water + water);
            }
            if (food > 0)
            {
                _trays.AdjustNutrient((bed, tray), -food);
                m.Food = Math.Min(100, m.Food + food + (life.Inherited(1) ? 1 : 0));
            }
        }
        else if (m.Stage < 3 || !m.Braced)
            m.Water = Math.Max(0, m.Water - (m.Stage < 3 ? 2 : 1));
        else if (m.Braced)
            SipNearby(ent, m.Root == 2 ? 8 : 2);
        if (m.Stage == 3 && m.Root == 3 && m.Food >= 3 && m.Water < 15)
        {
            m.Water += 6;
            m.Food -= 3;
        }
        if (m.Stage == 3 && m.Crown == 0 && m.Water >= 20 && m.Food < 100 && m.Braced)
        {
            m.Water--;
            m.Food++;
        }
        FeedGrafts(ent, life);
        if (m.Water == 0)
            Hit(ent, ent, "Heat", 4);
        Dirty(ent);
    }

    private TimeSpan _next;
    public override void Update(float frameTime)
    {
        if (_time.CurTime < _next)
            return;
        _next = _time.CurTime + TimeSpan.FromSeconds(0.25);
        var query = EntityQueryEnumerator<VenusMotherComponent, VenusLifeComponent>();
        while (query.MoveNext(out var uid, out var m, out var life))
        {
            if (life.Dead)
                continue;
            if (life.Captive != null)
                Digest((uid, m), life);
            if (life.Awakened)
                UpdateGarden((uid, m), life);
            if (life.ClosedUntil != default && life.ClosedUntil <= _time.CurTime)
            {
                life.ClosedUntil = default;
                _appearance.SetData(uid, VenusVisual.Closed, false);
            }
            if (life.NextTick > _time.CurTime || !life.Awakened)
                continue;

            life.NextTick = _time.CurTime + TimeSpan.FromSeconds(4);
            Nourish((uid, m), life);
        }
        CheckTraps();
        UpdateConsumers();
    }
}
