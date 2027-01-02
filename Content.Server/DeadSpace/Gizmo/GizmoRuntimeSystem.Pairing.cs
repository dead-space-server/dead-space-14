// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.CartridgeLoader;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.PDA;
using Content.Shared.Verbs;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;

namespace Content.Server.DeadSpace.Gizmo;

[RegisterComponent]
public sealed partial class GizmoProgramComponent : Component
{
    public TimeSpan NextRequest;
}

public sealed partial class GizmoRuntimeSystem
{
    private bool Online(Device dev) =>
        !TerminatingOrDeleted(dev) && !dev.Comp.Tripped && !dev.Comp.OutOfPower && !dev.Comp.HardwareChanged &&
        !dev.Comp.Suspended && !Restricted(dev, "radio") &&
        TryComp<GizmoCaseComponent>(dev, out var body) && Operational(dev, body);

    private bool Wireless(Device device) => Online(device) && Module(device, GizmoPartRole.Wireless, out _);

    private Device? Peer(Device remote)
    {
        var link = remote.Comp;
        if (link.PairedDevice is not { } target || link.Operator == null || link.Operator != link.PairedOperator ||
            !TryComp<GizmoRuntimeComponent>(target, out var unit) || unit.Operator != link.Operator ||
            unit.Board != link.PairedBoard || !Wireless(remote) || !Wireless((target, unit)) ||
            Transform(target).MapID != Transform(remote).MapID)
            return null;
        var grid = Transform(remote).GridUid;
        if (!_transform.GetMapCoordinates(remote).InRange(_transform.GetMapCoordinates(target), WirelessRange) &&
            (grid != Transform(target).GridUid || !ServerOnGrid(grid)))
            return null;
        return (target, unit);
    }

    private bool PairRemote(Device target, EntityUid item, EntityUid user)
    {
        if (target.Comp.Operator != user || !_hands.IsHolding(user, item) || !InReach(user, target) ||
            !_panelBlocker.CanInteract(user, target))
            return false;
        if (HasComp<PdaComponent>(item) && HasComp<CartridgeLoaderComponent>(item) &&
            target.Comp.Hardware.Contains("PdaLink") && target.Comp.Layout != null && Online(target))
        {
            if (_pdaLoader.HasProgram<GizmoProgramComponent>(item))
                return false;
            var installed = _pdaLoader.InstallProgram(item, "GizmoProgramCartridge");
            _popup.PopupEntity(Loc.GetString(installed ? "gizmo-pda-installed" : "gizmo-pda-full"), target, user);
            return true;
        }

        if (!TryComp<GizmoPanelComponent>(item, out var panel) || !(panel.Portable || panel.FromDisplay) ||
            !TryComp<GizmoRuntimeComponent>(item, out var remote) || remote.Operator != user ||
            !Wireless((item, remote)) || !Wireless(target))
            return false;
        Device receiver = (item, remote);
        if (TryComp<GizmoPanelComponent>(target, out var wall) && wall.Wall && remote.PairedDevice != null)
        {
            if (Peer(receiver) is not { } source || source.Owner == target.Owner)
                return false;
            receiver = target;
            target = source;
        }
        receiver.Comp.PairedDevice = target.Owner;
        receiver.Comp.PairedBoard = target.Comp.Board;
        receiver.Comp.PairedOperator = user;
        _popup.PopupEntity(Loc.GetString("gizmo-pair-ok", ("device", receiver.Owner), ("target", target.Owner)), item, user);
        return true;
    }

    private void AddUnpair(EntityUid uid, EntityUid user, GetVerbsEvent<AlternativeVerb> args)
    {
        if (!TryComp<GizmoRuntimeComponent>(uid, out var live) || live.PairedDevice == null || live.Operator != user)
            return;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("gizmo-pair-clear"),
            Act = () =>
            {
                if (!TryComp<GizmoRuntimeComponent>(uid, out var current) || current != live ||
                    current.Operator != user || !InReach(user, uid) || !_panelBlocker.CanInteract(user, uid))
                    return;
                ReleaseDevice(uid);
                current.PairedDevice = current.PairedBoard = current.PairedOperator = null;
                _popup.PopupEntity(Loc.GetString("gizmo-pair-cleared"), uid, user);
            },
        });
    }

    private bool CarriesPda(EntityUid user, EntityUid pda) =>
        _hands.IsHolding(user, pda) || _inventory.TryGetSlotEntity(user, "id", out var pocket) && pocket == pda;

    private bool PdaApplication(EntityUid pda, Device dev) =>
        dev.Comp.Operator is { } owner && !TerminatingOrDeleted(owner) && CarriesPda(owner, pda) &&
        dev.Comp.Layout != null && dev.Comp.Hardware.Contains("PdaLink") && Online(dev) &&
        _transform.GetMapCoordinates(pda).InRange(_transform.GetMapCoordinates(dev), WirelessRange) &&
        _pdaLoader.HasProgram<GizmoProgramComponent>(pda);

    private void RefreshPrograms(EntityUid pda)
    {
        var apps = new Dictionary<NetEntity, string>();
        if (Holder(pda) is { } user)
        {
            foreach (var dev in _lookup.GetEntitiesInRange<GizmoRuntimeComponent>(Transform(user).Coordinates, WirelessRange))
            {
                if (dev.Comp.Operator != user || !PdaApplication(pda, dev))
                    continue;
                var title = dev.Comp.Layout!.Title;
                apps[GetNetEntity(dev.Owner)] = title == "" ? Name(dev.Owner) : title;
                if (apps.Count >= 12)
                    break;
            }
        }
        _pdaLoader.UpdateCartridgeUiState(pda, new GizmoProgramState(apps));
    }

    private void OnProgram(EntityUid uid, GizmoProgramComponent program, CartridgeMessageEvent args)
    {
        if (args is not GizmoProgramMessage message || !TryComp<CartridgeComponent>(uid, out var cartridge) ||
            cartridge.LoaderUid is not { } pda || GetNetEntity(pda) != args.LoaderUid ||
            program.NextRequest > _timing.CurTime || !CarriesPda(args.Actor, pda) || !_panelBlocker.CanInteract(args.Actor, pda))
            return;
        program.NextRequest = _timing.CurTime + TimeSpan.FromSeconds(0.25);
        if (GetEntity(message.Device) is { } target && TryComp<GizmoRuntimeComponent>(target, out var live) &&
            live.Operator == args.Actor && PdaApplication(pda, (target, live)))
        {
            var panel = EnsureComp<GizmoPanelComponent>(pda);
            panel.Wall = false;
            panel.Portable = true;
            Dirty(pda, panel);
            if (!_scopeUi.HasUi(pda, GizmoPanelKey.Screen))
                _scopeUi.SetUi(pda, GizmoPanelKey.Screen, new InterfaceData("GizmoPanelBoundUserInterface"));
            OpenPanel(pda, args.Actor, (target, live));
        }
        RefreshPrograms(pda);
    }
}
