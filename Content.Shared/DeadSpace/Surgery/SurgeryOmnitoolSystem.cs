// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Examine;
using Content.Shared.Hands;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Surgery;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class SurgeryOmnitoolComponent : Component
{
    [AutoNetworkedField]
    public bool Enabled;

    [AutoNetworkedField]
    public SurgeryVerbKind Primary = SurgeryVerbKind.Inspect;

    [AutoNetworkedField]
    public SurgeryVerbKind Alternative = SurgeryVerbKind.Inspect;

    [AutoNetworkedField]
    public bool Switched;

    [AutoNetworkedField]
    public bool BrainField;

    [AutoNetworkedField]
    public NeuroTool? Neural;

    private static readonly NeuroTool[] NeuralTools =
    [
        NeuroTool.Electrode, NeuroTool.Probe, NeuroTool.Pulse, NeuroTool.Seal,
        NeuroTool.Drain, NeuroTool.Repair, NeuroTool.Forceps,
    ];

    public SurgeryVerbKind Displayed = SurgeryVerbKind.Inspect;

    public SurgeryVerbKind Selected => Neural != null ? SurgeryVerbKind.Inspect : Switched ? Alternative : Primary;
    public bool CanSwitch => BrainField || Primary != SurgeryVerbKind.Inspect && Alternative != SurgeryVerbKind.Inspect;

    public SurgeryVerbKind Visual => Neural switch
    {
        NeuroTool.Forceps or NeuroTool.Electrode => SurgeryVerbKind.Clamp,
        NeuroTool.Seal or NeuroTool.Pulse => SurgeryVerbKind.Cauterize,
        NeuroTool.Probe or NeuroTool.Drain or NeuroTool.Repair => SurgeryVerbKind.Retract,
        _ => Selected,
    };

    public void NextTool()
    {
        if (Neural is { } current)
        {
            var next = Array.IndexOf(NeuralTools, current) + 1;
            Neural = next < NeuralTools.Length ? NeuralTools[next]
                : Primary == SurgeryVerbKind.Inspect ? NeuralTools[0] : null;
            Switched = false;
        }
        else if (BrainField && (Switched || Alternative == SurgeryVerbKind.Inspect))
        {
            Neural = NeuralTools[0];
            Switched = false;
        }
        else
            Switched = !Switched;
    }

    public bool CanUse(SurgeryVerbKind verb) => Enabled && Selected != SurgeryVerbKind.Inspect
        && (Selected == verb || Selected == SurgeryVerbKind.Extract && verb == SurgeryVerbKind.PullEmbedded);

    public static string State(SurgeryVerbKind verb) => verb switch
    {
        SurgeryVerbKind.Incise => "Omnihand-med_scalpel",
        SurgeryVerbKind.Amputate or SurgeryVerbKind.SawBone => "Omnihand-med_saw",
        SurgeryVerbKind.Cauterize or SurgeryVerbKind.Stanch => "Omnihand-med_cautery",
        SurgeryVerbKind.Retract => "Omnihand-med_retractor",
        SurgeryVerbKind.Clamp or SurgeryVerbKind.Extract or SurgeryVerbKind.PullEmbedded => "Omnihand-med_hemostat",
        _ => "Omnihand-med_empty",
    };
}

[RegisterComponent]
public sealed partial class SurgeryOmnitoolHandComponent : Component;

[Serializable, NetSerializable]
public sealed class SurgerySwitchToolMessage : EntityEventArgs
{
}

public sealed partial class SurgeryOmnitoolSystem : EntitySystem
{
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedVirtualItemSystem _virtual = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SurgeryOmnitoolComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<SurgeryOmnitoolComponent, GotUnequippedEvent>(OnUnequipped);
        SubscribeLocalEvent<SurgeryOmnitoolComponent, VirtualItemDeletedEvent>(OnHandReleased);
        SubscribeLocalEvent<SurgeryOmnitoolComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<SurgeryOmnitoolComponent, GetVerbsEvent<AlternativeVerb>>(OnAlternate);
    }

    private EntityUid? Worn(EntityUid user)
    {
        return _inventory.TryGetSlotEntity(user, "gloves", out var gloves) && HasComp<SurgeryOmnitoolComponent>(gloves)
            ? gloves : null;
    }

    public EntityUid? Active(EntityUid user)
    {
        if (!_hands.TryGetActiveItem(user, out var held)
            || !TryComp<VirtualItemComponent>(held, out var hand)
            || Worn(user) is not { } gloves || hand.BlockingEntity != gloves)
            return null;

        return Comp<SurgeryOmnitoolComponent>(gloves).Enabled ? gloves : null;
    }

    private void OnActivate(Entity<SurgeryOmnitoolComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || Worn(args.User) != ent.Owner)
            return;

        args.Handled = true;
        if (ent.Comp.Enabled)
        {
            Disable(ent, args.User);
            _popup.PopupPredicted(Loc.GetString("surgery-omni-off"), args.User, args.User);
            return;
        }

        if (!TryComp<HandsComponent>(args.User, out var hands) || hands.ActiveHandId == null
            || _hands.GetEmptyHandCount((args.User, hands)) != hands.Count)
        {
            _popup.PopupPredicted(Loc.GetString("surgery-omni-hands-full"), args.User, args.User);
            return;
        }

        foreach (var id in _hands.EnumerateHands((args.User, hands)))
        {
            if (!_virtual.TrySpawnVirtualItemInHand(ent.Owner, args.User, out var item, empty: id)
                || !_hands.TryGetHeldItem((args.User, hands), id, out var held) || held != item)
            {
                if (item != null)
                    PredictedQueueDel(item.Value);
                _virtual.DeleteInHandsMatching(args.User, ent.Owner);
                return;
            }

            EnsureComp<SurgeryOmnitoolHandComponent>(item.Value);
        }

        ent.Comp.Enabled = true;
        ent.Comp.Neural = ent.Comp.BrainField ? NeuroTool.Electrode : null;
        ent.Comp.Switched = false;
        Dirty(ent);
        _popup.PopupPredicted(Loc.GetString("surgery-omni-on"), args.User, args.User);
    }

    private void Disable(Entity<SurgeryOmnitoolComponent> ent, EntityUid user)
    {
        if (!ent.Comp.Enabled)
            return;

        ent.Comp.Enabled = false;
        ent.Comp.Neural = null;
        ent.Comp.Switched = false;
        Dirty(ent);
        _virtual.DeleteInHandsMatching(user, ent.Owner);
    }

    private void OnHandReleased(Entity<SurgeryOmnitoolComponent> ent, ref VirtualItemDeletedEvent args)
    {
        Disable(ent, args.User);
    }

    private void OnExamine(Entity<SurgeryOmnitoolComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString(ent.Comp.Enabled ? "surgery-omni-on" : "surgery-omni-off"));
    }

    private void OnUnequipped(Entity<SurgeryOmnitoolComponent> ent, ref GotUnequippedEvent args)
    {
        Disable(ent, args.Equipee);
        ent.Comp.Primary = ent.Comp.Alternative = SurgeryVerbKind.Inspect;
        ent.Comp.BrainField = false;
        Dirty(ent);
    }

    private void OnAlternate(Entity<SurgeryOmnitoolComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !ent.Comp.CanSwitch || Active(args.User) != ent.Owner)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("surgery-omni-next"),
            Act = () => Switch(user),
        });
    }

    public void Switch(EntityUid user)
    {
        if (Active(user) is not { } gloves || !TryComp<SurgeryOmnitoolComponent>(gloves, out var omni) || !omni.CanSwitch)
            return;

        omni.NextTool();
        Dirty(gloves, omni);
    }

    public void Prepare(EntityUid user, SurgeryVerbKind step = SurgeryVerbKind.Inspect,
        SurgeryVerbKind other = SurgeryVerbKind.Inspect, bool machine = false, bool plant = false, bool soft = false, bool brainField = false)
    {
        if (Worn(user) is not { } gloves || !TryComp<SurgeryToolComponent>(gloves, out var tool))
            return;

        var omni = Comp<SurgeryOmnitoolComponent>(gloves);
        var allowed = tool.VerbsFor(machine, plant, soft);
        var primary = allowed.Contains(step) ? step : SurgeryVerbKind.Inspect;
        var alternate = other != primary && allowed.Contains(other) ? other : SurgeryVerbKind.Inspect;
        if (primary == SurgeryVerbKind.Inspect)
            (primary, alternate) = (alternate, primary);
        var neural = brainField && !machine && !soft;
        if (omni.Primary == primary && omni.Alternative == alternate && omni.BrainField == neural)
            return;

        if (omni.BrainField != neural)
        {
            omni.BrainField = neural;
            omni.Neural = neural && omni.Enabled ? NeuroTool.Electrode : null;
        }
        omni.Primary = primary;
        omni.Alternative = alternate;
        omni.Switched = false;
        Dirty(gloves, omni);
    }
}
