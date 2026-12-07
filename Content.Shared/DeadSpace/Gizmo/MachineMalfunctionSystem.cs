// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.Power.Components;
using Content.Shared.Tools.Systems;
using Content.Shared.UserInterface;

namespace Content.Shared.DeadSpace.Gizmo;

public sealed class MachineMalfunctionSystem : EntitySystem
{
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedToolSystem _tool = default!;
    [Dependency] private readonly SharedPowerReceiverSystem _power = default!;
    [Dependency] private readonly SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MachineMalfunctionComponent, ActivatableUIOpenAttemptEvent>(OnOpenAttempt);
        SubscribeLocalEvent<MachineMalfunctionComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<MachineMalfunctionComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<MachineMalfunctionComponent, MachineRepairDoAfterEvent>(OnRepaired);
    }

    public bool Break(EntityUid uid)
    {
        if (!HasComp<MalfunctionableComponent>(uid) || HasComp<MachineMalfunctionComponent>(uid))
            return false;

        var comp = EnsureComp<MachineMalfunctionComponent>(uid);
        if (TryComp<SharedApcPowerReceiverComponent>(uid, out var receiver))
        {
            comp.WasPowerDisabled = receiver.PowerDisabled;
            _power.SetPowerDisabled(uid, true, receiver);
        }

        Dirty(uid, comp);
        _ui.CloseUis(uid);
        return true;
    }

    public void Repair(EntityUid uid)
    {
        if (!TryComp<MachineMalfunctionComponent>(uid, out var comp))
            return;

        var was = comp.WasPowerDisabled;
        RemComp<MachineMalfunctionComponent>(uid);
        if (TryComp<SharedApcPowerReceiverComponent>(uid, out var receiver))
            _power.SetPowerDisabled(uid, was, receiver);
    }

    private void OnOpenAttempt(Entity<MachineMalfunctionComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (!args.Silent)
            _popup.PopupClient(Loc.GetString("machine-malfunction-blocked"), ent, args.User, PopupType.SmallCaution);
        args.Cancel();
    }

    private void OnExamined(Entity<MachineMalfunctionComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("machine-malfunction-examine"));
    }

    private void OnInteractUsing(Entity<MachineMalfunctionComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<MalfunctionableComponent>(ent, out var malf))
            return;

        if (!_tool.HasQuality(args.Used, malf.RepairTool))
            return;

        args.Handled = _tool.UseTool(args.Used, args.User, ent, malf.RepairDelay, malf.RepairTool, new MachineRepairDoAfterEvent());
    }

    private void OnRepaired(Entity<MachineMalfunctionComponent> ent, ref MachineRepairDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;
        Repair(ent);
        _popup.PopupPredicted(Loc.GetString("machine-malfunction-repaired"), ent, args.User);
    }
}
