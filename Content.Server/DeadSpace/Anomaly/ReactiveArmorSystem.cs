// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Electrocution;
using Content.Server.Fluids.EntitySystems;
using Content.Server.Lightning;
using Content.Server.Physics.Controllers;
using Content.Shared.Anomaly;
using Content.Shared.Anomaly.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Emp;
using Content.Shared.Examine;
using Content.Shared.Inventory;
using Content.Shared.Maps;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.RepulseAttract;
using Content.Shared.Slippery;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Anomaly;

public sealed partial class ReactiveArmorSystem : EntitySystem
{
    [Dependency] private ChaoticJumpSystem _jump = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private ElectrocutionSystem _electrocution = default!;
    [Dependency] private FlammableSystem _flammable = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private LightningSystem _lightning = default!;
    [Dependency] private MovementModStatusSystem _movement = default!;
    [Dependency] private PuddleSystem _puddle = default!;
    [Dependency] private RepulseAttractSystem _repulse = default!;
    [Dependency] private SharedAnomalyCoreSystem _core = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedEmpSystem _emp = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SlipperySystem _slippery = default!;
    [Dependency] private TurfSystem _turf = default!;

    private static readonly EntProtoId ColdStatus = "AnomalyColdStatusEffect";
    private static readonly ProtoId<ReagentPrototype> Lubricant = "SpaceLube";

    /// <summary>Лужа меньше 15 единиц не скользкая.</summary>
    private const int LubricantAmount = 30;

    /// <summary>Радиус внутри тела нападающего: импульс достаёт до его вещей, но не до владельца брони рядом.</summary>
    private const float EmpRange = 0.2f;

    private static readonly Vector2[] Around = { new(1f, 0f), new(-1f, 0f), new(0f, 1f), new(0f, -1f) };

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ReactiveArmorComponent, InventoryRelayedEvent<DamageModifyEvent>>(OnDamageModify);
        SubscribeLocalEvent<ReactiveArmorComponent, ExaminedEvent>(OnExamined);
    }

    private void OnExamined(Entity<ReactiveArmorComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        if (GetCore(ent) is not { } core)
            args.PushMarkup(Loc.GetString("reactive-armor-no-core"));
        else if (core.Comp.IsDecayed)
            args.PushMarkup(Loc.GetString("reactive-armor-charges", ("count", core.Comp.Charge)));
        else
            args.PushMarkup(Loc.GetString("reactive-armor-charged"));
    }

    private void OnDamageModify(Entity<ReactiveArmorComponent> ent, ref InventoryRelayedEvent<DamageModifyEvent> args)
    {
        var wearer = args.Owner;
        if (args.Args.Origin is not { } attacker ||
            attacker == wearer ||
            args.Args.Damage.GetTotal() <= 0 ||
            _timing.CurTime < ent.Comp.NextReaction ||
            GetCore(ent) is not { } core ||
            GetReaction(ent.Comp, core) is not { } reaction ||
            !_random.Prob(ent.Comp.Chance) ||
            !_core.TryUseCharge(core))
        {
            return;
        }

        // До самой реакции: ответный урон может вернуться сюда же.
        ent.Comp.NextReaction = _timing.CurTime + ent.Comp.Cooldown;
        args.Args.Damage = new DamageSpecifier();
        _audio.PlayPvs(ent.Comp.Sound, wearer);
        _popup.PopupEntity(Loc.GetString("reactive-armor-react", ("armor", ent.Owner)), wearer, PopupType.Medium);
        React(ent, reaction, wearer, attacker);
    }

    private Entity<AnomalyCoreComponent>? GetCore(Entity<ReactiveArmorComponent> ent)
    {
        if (_itemSlots.GetItemOrNull(ent, ent.Comp.CoreSlotId) is not { } item || !TryComp<AnomalyCoreComponent>(item, out var core))
            return null;

        return (item, core);
    }

    private ReactiveArmorReaction? GetReaction(ReactiveArmorComponent comp, EntityUid core)
    {
        if (Prototype(core) is not { } proto)
            return null;

        return comp.Reactions.Find(r => r.Cores.Contains(proto.ID));
    }

    private void React(Entity<ReactiveArmorComponent> ent, ReactiveArmorReaction reaction, EntityUid wearer, EntityUid attacker)
    {
        var coords = Transform(wearer).Coordinates;
        var reached = !TerminatingOrDeleted(attacker) && _transform.InRange(coords, Transform(attacker).Coordinates, ent.Comp.Range);

        switch (reaction.Effect)
        {
            case ReactiveArmorEffect.Ignite when reached:
                _flammable.AdjustFireStacks(attacker, 4f, ignite: true);
                break;
            case ReactiveArmorEffect.Freeze when reached:
                _movement.TryUpdateMovementSpeedModDuration(attacker, ColdStatus, TimeSpan.FromSeconds(5), 0.5f);
                break;
            case ReactiveArmorEffect.Shock when reached:
                _lightning.ShootLightning(wearer, attacker, triggerLightningEvents: false);
                _electrocution.TryDoElectrocution(attacker, ent, 15, TimeSpan.FromSeconds(2), true);
                break;
            case ReactiveArmorEffect.Repulse:
                _repulse.TryRepulseAttract(_transform.GetMapCoordinates(wearer), wearer, 10f, ent.Comp.Range);
                break;
            case ReactiveArmorEffect.Teleport:
                _jump.Jump(wearer, 3f, 6f);
                break;
            case ReactiveArmorEffect.Heal:
                if (reaction.Damage != null)
                    _damageable.TryChangeDamage(wearer, reaction.Damage, true, false);
                break;
            case ReactiveArmorEffect.Emp when reached:
                _emp.EmpPulse(Transform(attacker).Coordinates, EmpRange, 5000f, TimeSpan.FromSeconds(10), wearer, predicted: false);
                break;
            case ReactiveArmorEffect.Slip when reached:
                SpillLubricant(attacker);
                break;
            case ReactiveArmorEffect.Spawn when reaction.Spawn is { } proto:
                foreach (var offset in Around)
                {
                    Spawn(proto, coords.Offset(offset));
                }

                break;
        }

        if (reached && reaction.Effect != ReactiveArmorEffect.Heal && reaction.Damage != null)
            _damageable.TryChangeDamage(attacker, reaction.Damage, origin: wearer);
    }

    /// <summary>Лужа под нападающим, на которой он сразу поскальзывается.</summary>
    private void SpillLubricant(EntityUid attacker)
    {
        if (_turf.TryGetTileRef(Transform(attacker).Coordinates, out var tile) &&
            _puddle.TrySpillAt(tile.Value, new Solution(Lubricant, LubricantAmount), out var puddle, tileReact: false) &&
            TryComp<SlipperyComponent>(puddle, out var slippery))
        {
            _slippery.TrySlip(puddle, slippery, attacker, requiresContact: false);
        }
    }
}
