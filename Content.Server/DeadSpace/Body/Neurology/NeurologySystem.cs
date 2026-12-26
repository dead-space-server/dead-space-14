// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Body.Components;
using Content.Shared.Body.Events;
using Content.Shared.Body.Systems;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Body.Neurology;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Rejuvenate;
using Content.Shared.Stunnable;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Body.Neurology;

public sealed partial class NeurologySystem : EntitySystem
{
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _time = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    private static readonly EntProtoId SlimeCore = "SentientSlimeCore";
    private static readonly ProtoId<BrainLayoutPrototype> DefaultLayout = "Human";
    private float _elapsed;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MobStateComponent, RejuvenateEvent>(OnRejuvenate);
        SubscribeLocalEvent<LimbBodyComponent, BrainImpactEvent>(OnImpact);
        SubscribeLocalEvent<BrainComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<BrainTissueComponent, OrganAddedToBodyEvent>(OnAdded);
        SubscribeLocalEvent<BrainTissueComponent, OrganRemovedFromBodyEvent>(OnRemoved);
    }

    // BrainComponent also transfers the mind for organs without neural tissue, e.g. a slime core.
    private void OnMapInit(Entity<BrainComponent> ent, ref MapInitEvent args)
    {
        if (MetaData(ent.Owner).EntityPrototype?.ID != SlimeCore.Id)
            EnsureComp<BrainTissueComponent>(ent.Owner);
    }

    // Organs can be attached before LimbBody's MapInit.
    public bool HasBrainAnatomy(EntityUid uid)
    {
        return !TryComp<HumanoidAppearanceComponent>(uid, out var look)
               || !_proto.TryIndex<LimbSpeciesPrototype>(look.Species, out var profile)
               || profile.Organs.Contains(LimbOrgan.Brain);
    }

    private void OnAdded(Entity<BrainTissueComponent> ent, ref OrganAddedToBodyEvent args)
    {
        if (HasBrainAnatomy(args.Body) && Anatomy(args.Body, ent.Owner).Damage.Any(v => v != 0))
            EnsureComp<CranialComponent>(args.Body);
    }

    private void OnRemoved(Entity<BrainTissueComponent> ent, ref OrganRemovedFromBodyEvent args)
    {
        if (!TerminatingOrDeleted(args.OldBody))
            ClearLoss(args.OldBody);
    }

    public EntityUid? Organ(EntityUid uid)
    {
        if (!HasBrainAnatomy(uid))
            return null;

        foreach (var organ in _body.GetBodyOrgans(uid))
        {
            if (HasComp<BrainTissueComponent>(organ.Id))
                return organ.Id;
        }
        return null;
    }

    public BrainTissueComponent? Tissue(EntityUid uid)
    {
        if (Organ(uid) is not { } organ)
            return null;
        return Anatomy(uid, organ);
    }

    private BrainTissueComponent Anatomy(EntityUid uid, EntityUid organ)
    {
        if (TryComp<BrainTissueComponent>(organ, out var tissue) && tissue.Functions.Length == BrainMap.Half)
            return tissue;

        var species = CompOrNull<HumanoidAppearanceComponent>(uid)?.Species.Id ?? "Human";
        if (!_proto.TryIndex<BrainLayoutPrototype>(species, out var layout))
            layout = _proto.Index(DefaultLayout);
        var order = layout.Order.ToArray();
        var roll = _random.Next(100);
        for (var n = roll < 70 ? 0 : roll < 95 ? 1 : 3; n > 0; n--)
        {
            var a = _random.Next(BrainMap.Half);
            var b = (a + _random.Next(1, BrainMap.Half)) % BrainMap.Half;
            (order[a], order[b]) = (order[b], order[a]);
        }

        tissue = EnsureComp<BrainTissueComponent>(organ);
        tissue.Functions = order;
        tissue.Crossed = layout.Crossed;
        tissue.Shape = layout.Shape;
        tissue.Palette = layout.Palette;
        return tissue;
    }

    private void OnRejuvenate(EntityUid uid, MobStateComponent mob, RejuvenateEvent args)
    {
        RemComp<CranialComponent>(uid);
        ClearLoss(uid);
        if (Organ(uid) is not { } organ || !TryComp<BrainTissueComponent>(organ, out var brain))
            return;

        Array.Clear(brain.Damage);
        Array.Clear(brain.Heat);
        brain.Shorts = 0;
        brain.Hot = 0;
        brain.EmptySockets = 0;
        brain.Legs = 0;
        brain.Recovery = 0;
        if (brain.Shape == BrainShape.Processor)
        {
            var changed = new ProcessorFaultChangedEvent();
            RaiseLocalEvent(uid, ref changed);
        }
    }

    private void OnImpact(Entity<LimbBodyComponent> ent, ref BrainImpactEvent args)
    {
        if (args.Damage < (args.Penetrating ? 8f : 15f)
            || !_random.Prob(Math.Clamp(args.Damage / (args.Penetrating ? 45f : 85f), 0f, 1f))
            || Tissue(ent.Owner) is not { } brain)
            return;

        var i = _random.Next(BrainMap.Count);
        var head = EnsureComp<CranialComponent>(ent.Owner);
        var mechanical = brain.Shape == BrainShape.Processor;
        if (!mechanical)
        {
            head.Blood[i] = (byte) Math.Min(60, head.Blood[i] + 10 + (int) (args.Damage / 3));
            head.Swelling[i] = (byte) Math.Min(50, head.Swelling[i] + 12);
            if (args.Penetrating || args.Damage >= 36)
                head.Bleeding |= BrainMap.Bit(i);
        }
        if (mechanical || args.Penetrating || args.Damage > 24)
            Injure(brain, i, args.Damage > 40 ? 2 : 1);
        Refresh(ent.Owner, head, brain);
    }

    public void Injure(BrainTissueComponent brain, int i, int severity)
    {
        if (brain.Damage[i] == 0 && _random.Prob(0.5f))
            brain.Legs |= BrainMap.Bit(i);
        brain.Damage[i] = (byte) Math.Min(BrainMap.Destroyed, brain.Damage[i] + severity);
        brain.Recovery = 0;
        if (brain.Shape != BrainShape.Processor)
            return;

        if (brain.Damage[i] == BrainMap.Destroyed)
            brain.Shorts &= ~BrainMap.Bit(i);
        else
        {
            brain.Shorts |= BrainMap.Bit(i);
            brain.Heat[i] = Math.Max(brain.Heat[i], (byte) (brain.Damage[i] * 15));
        }
    }

    public void Stimulate(EntityUid uid, BrainTissueComponent brain, int i)
    {
        var head = EnsureComp<CranialComponent>(uid);
        head.Probe = i;
        head.ProbeUntil = _time.CurTime + TimeSpan.FromSeconds(2);
        var stimulus = new BrainStimulusEvent(brain.Functions[i % BrainMap.Half], Left(brain, i));
        RaiseLocalEvent(uid, ref stimulus);
        var prefix = brain.Shape == BrainShape.Processor ? "neuro-test-" : "neuro-stimulus-";
        _popup.PopupEntity(Loc.GetString(prefix + stimulus.Function.ToString().ToLowerInvariant(),
            ("side", Loc.GetString(stimulus.Left ? "neuro-left" : "neuro-right"))), uid, uid);
        Refresh(uid, head, brain);
    }

    private static bool Left(BrainTissueComponent brain, int i) => (i < BrainMap.Half) != brain.Crossed;

    public override void Update(float frameTime)
    {
        _elapsed += frameTime;
        if (_elapsed < 1f)
            return;
        _elapsed -= 1f;
        var query = EntityQueryEnumerator<CranialComponent>();
        while (query.MoveNext(out var uid, out var head))
        {
            if (Tissue(uid) is not { } brain)
                continue;
            head.Tick++;
            if (head.ProbeUntil <= _time.CurTime)
                head.Probe = -1;
            if (brain.Shape == BrainShape.Processor)
            {
                if (TickProcessor(brain))
                {
                    var changed = new ProcessorFaultChangedEvent();
                    RaiseLocalEvent(uid, ref changed);
                }
            }
            else
                TickTissue(brain, head);

            Refresh(uid, head, brain);
            if (head.Total == 0 && head.Probe < 0 && head.Bleeding == 0 && brain.Damage.All(v => v == 0) && !brain.Heat.Any(v => v > 0))
            {
                ClearLoss(uid);
                RemCompDeferred<CranialComponent>(uid);
            }
        }
    }

    internal bool TickProcessor(BrainTissueComponent brain)
    {
        var shorts = brain.Shorts;
        var hot = brain.Hot;
        brain.Hot = 0;
        for (var i = 0; i < BrainMap.Count; i++)
        {
            var bit = BrainMap.Bit(i);
            if ((brain.Shorts & bit) != 0)
            {
                if (++brain.Heat[i] >= 100)
                    Injure(brain, i, BrainMap.Destroyed);
            }
            else
                brain.Heat[i] = (byte) Math.Max(0, brain.Heat[i] - 5);
            if (brain.Heat[i] >= BrainMap.Overheated)
                brain.Hot |= bit;
        }
        return shorts != brain.Shorts || hot != brain.Hot;
    }

    private void TickTissue(BrainTissueComponent brain, CranialComponent head)
    {
        var recover = ++brain.Recovery >= 300;
        var worst = 0;
        for (var i = 0; i < BrainMap.Count; i++)
        {
            if (recover && brain.Damage[i] == 1)
                brain.Damage[i] = 0;
            if ((head.Bleeding & BrainMap.Bit(i)) != 0)
            {
                if (head.Tick % 3 == 0 && head.Blood[i] < 95)
                    head.Blood[i]++;
            }
            else if (head.Tick % 12 == 0 && head.Blood[i] > 0)
                head.Blood[i]--;
            if (head.Tick % 8 == 0 && head.Swelling[i] > 0)
                head.Swelling[i]--;
            if (head.Blood[i] + head.Swelling[i] > head.Blood[worst] + head.Swelling[worst])
                worst = i;
        }
        if (recover)
            brain.Recovery = 0;
        if (head.Total < 90)
            head.Critical = 0;
        else if (++head.Critical >= 90)
        {
            head.Critical = 0;
            Injure(brain, worst, 1);
        }
    }

    private void ClearLoss(EntityUid uid)
    {
        if (RemComp<NeurologicalComponent>(uid))
            _movement.RefreshMovementSpeedModifiers(uid);
    }

    public void Refresh(EntityUid uid, CranialComponent head, BrainTissueComponent brain)
    {
        head.Pressure = brain.Shape == BrainShape.Processor ? 0 : Math.Min(100, head.Total);
        var loss = EnsureComp<NeurologicalComponent>(uid);
        var processor = brain.Shape == BrainShape.Processor;
        var changed = loss.Pressure != head.Pressure || loss.Processor != processor;
        loss.Processor = processor;
        loss.Pressure = head.Pressure;
        var legs = 0;
        for (var i = 0; i < BrainMap.Count; i++)
        {
            var function = brain.Functions[i % BrainMap.Half];
            var left = Left(brain, i);
            var index = (int) function + (left ? 0 : BrainMap.Half);
            var compression = brain.Shape == BrainShape.Processor
                ? ((brain.Hot & BrainMap.Bit(i)) != 0 ? 2 : 0)
                : Math.Min(3, (head.Blood[i] + head.Swelling[i]) / 28);
            var value = (byte) Math.Max(brain.Damage[i], compression);
            if (i == head.Probe)
                value = Math.Max(value, (byte) 2);
            if (loss.Loss[index] != value)
            {
                loss.Loss[index] = value;
                changed = true;
            }
            if (function != BrainFunction.Movement || value == 0)
                continue;
            if ((brain.Legs & BrainMap.Bit(i)) != 0)
                legs |= left ? 1 : 2;
            else if ((value == 3 || value == 2 && head.Tick % 25 == 0) && TryComp<HandsComponent>(uid, out var hands))
            {
                foreach (var (id, hand) in hands.Hands)
                {
                    if (hand.Location == (left ? HandLocation.Left : HandLocation.Right) && _hands.TryGetHeldItem((uid, hands), id, out var held))
                        _hands.TryDrop((uid, hands), held.Value);
                }
            }
        }

        if (changed || legs != loss.MotorLegs)
        {
            loss.MotorLegs = legs;
            Dirty(uid, loss);
            _movement.RefreshMovementSpeedModifiers(uid);
        }
        if (head.Tick > 0 && head.Tick % 30 == 0 && (head.Pressure >= 80 || loss.Worst(BrainFunction.Arousal) >= 3))
            _stun.TryAddParalyzeDuration(uid, TimeSpan.FromSeconds(3));
    }
}
