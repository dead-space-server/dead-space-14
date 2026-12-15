// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Clothing.EntitySystems;
using Content.Shared.Examine;
using Content.Shared.Hands.Components;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Containers;

namespace Content.Shared.DeadSpace.Surgery;

public sealed partial class SurgeryOmnitoolSystem : EntitySystem
{
    [Dependency] private ClothingSystem _clothing = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SurgeryOmnitoolComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<SurgeryHandBusyComponent, ContainerIsInsertingAttemptEvent>(OnBusyHandInsert);
        SubscribeLocalEvent<SurgeryOmnitoolComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<SurgeryOmnitoolComponent, ActivateInWorldEvent>(OnActivateInWorld);
        SubscribeLocalEvent<SurgeryOmnitoolComponent, GetVerbsEvent<AlternativeVerb>>(OnGetAltVerb);
        SubscribeLocalEvent<SurgeryOmnitoolComponent, ExaminedEvent>(OnExamined);
    }

    private void OnMapInit(EntityUid uid, SurgeryOmnitoolComponent component, MapInitEvent args)
    {
        if (!component.Active)
            component.Mode = 0;

        Apply(uid, component, component.Mode);
    }

    private void OnBusyHandInsert(Entity<SurgeryHandBusyComponent> ent, ref ContainerIsInsertingAttemptEvent args)
    {
        if (args.Cancelled || ent.Comp.Hand == null || args.Container.ID != ent.Comp.Hand)
            return;

        if (Equipped(ent.Owner) != null)
            args.Cancel();
    }

    private void OnUseInHand(EntityUid uid, SurgeryOmnitoolComponent component, UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        SetActive(uid, component, !component.Active, args.User);
    }

    private void OnActivateInWorld(EntityUid uid, SurgeryOmnitoolComponent component, ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        args.Handled = true;
        SetActive(uid, component, !component.Active, args.User);
    }

    private void OnGetAltVerb(EntityUid uid, SurgeryOmnitoolComponent component, GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !args.CanComplexInteract)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString(component.Active ? "surgery-omnitool-deactivate" : "surgery-omnitool-activate"),
            Act = () => SetActive(uid, component, !component.Active, user),
            Priority = 2
        });
    }

    private void OnExamined(EntityUid uid, SurgeryOmnitoolComponent component, ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString(component.Active
            ? "surgery-omnitool-examine-enabled"
            : "surgery-omnitool-examine-disabled"));
    }

    public EntityUid? Equipped(EntityUid user)
    {
        if (_inventory.TryGetSlotEntity(user, "gloves", out var gloves) && IsActive(gloves))
            return gloves;

        return null;
    }

    public bool Is(EntityUid? uid)
    {
        return uid is { } entity && HasComp<SurgeryOmnitoolComponent>(entity);
    }

    public bool IsActive(EntityUid? uid)
    {
        return uid is { } entity && TryComp<SurgeryOmnitoolComponent>(entity, out var comp) && comp.Active;
    }

    public void SetActive(EntityUid uid, SurgeryOmnitoolComponent component, bool active, EntityUid? user = null)
    {
        if (component.Active == active)
            return;

        component.Active = active;
        if (!active)
            component.Mode = 0;

        Apply(uid, component, component.Mode);
        Dirty(uid, component);

        if (user == null)
            return;

        var text = Loc.GetString(active ? "surgery-omnitool-activated" : "surgery-omnitool-deactivated");
        _popup.PopupClient(text, user.Value, user);
    }

    public void Sync(EntityUid? uid, SurgeryVerbKind? verb)
    {
        if (uid is not { } entity || !TryComp<SurgeryOmnitoolComponent>(entity, out var comp) || !comp.Active)
            return;

        var mode = ModeFor(comp, verb);
        if (mode == comp.Mode)
            return;

        Apply(entity, comp, mode);
        comp.Mode = mode;
        Dirty(entity, comp);
    }

    private static int ModeFor(SurgeryOmnitoolComponent component, SurgeryVerbKind? verb)
    {
        if (verb is { } kind)
        {
            for (var i = 0; i < component.Modes.Count; i++)
            {
                if (component.Modes[i].Verbs.Contains(kind))
                    return i;
            }
        }

        return 0;
    }

    private void Apply(EntityUid uid, SurgeryOmnitoolComponent component, int mode)
    {
        if (component.Modes.Count == 0)
            return;

        var index = Math.Clamp(mode, 0, component.Modes.Count - 1);
        _clothing.SetEquippedState(uid, component.Modes[index].EquippedState);
    }
}
