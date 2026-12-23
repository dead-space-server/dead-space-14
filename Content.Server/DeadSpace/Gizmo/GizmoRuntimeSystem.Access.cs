// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Power.Components;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Doors.Components;
using Content.Shared.Lock;
using Robust.Shared.Containers;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private readonly AccessReaderSystem _access = default!;

    private GizmoControlGrant? Authorize(EntityUid user, EntityUid target)
    {
        if (!_idCard.TryFindIdCard(user, out var card) || card.Owner == user ||
            !TryComp<AccessComponent>(card, out var access) || !access.Enabled ||
            !_access.IsAllowed(card.Owner, target))
            return null;

        return new GizmoControlGrant(target, card.Owner, user, access.Tags.Contains("Engineering"));
    }

    private bool CanControl(GizmoControlGrant grant, bool bolts = false) =>
        !TerminatingOrDeleted(grant.User) && !TerminatingOrDeleted(grant.Card) &&
        _idCard.TryFindIdCard(grant.User, out var held) && held.Owner == grant.Card &&
        TryComp<AccessComponent>(grant.Card, out var access) && access.Enabled &&
        (!bolts || grant.Bolts && access.Tags.Contains("Engineering")) &&
        _access.IsAllowed(grant.Card, grant.Target);

    private bool CanSwitch(EntityUid target) =>
        !HasComp<DoorComponent>(target) && !HasComp<MachineMalfunctionComponent>(target) &&
        (!TryComp<LockComponent>(target, out var deviceLock) || !deviceLock.Locked);

    private static bool HasPowerOutput(GizmoRuntimeComponent runtime) =>
        runtime.Roles.ContainsKey(GizmoPartRole.Usb) || runtime.Roles.ContainsKey(GizmoPartRole.Relay);

    private void OnControllerInserted(Entity<GizmoEmbeddedComponent> ent, ref EntGotInsertedIntoContainerMessage args)
    {
        if (args.Container.ID != "gizmo_control" || !TryComp<GizmoRuntimeComponent>(ent, out var runtime))
            return;

        runtime.PowerGrant = null;
        var pending = runtime.PendingInstall;
        runtime.PendingInstall = null;
        if (pending is not { } install || install.Host != args.Container.Owner || install.Time != _timing.CurTime ||
            !HasPowerOutput(runtime) || !HasComp<ApcPowerReceiverComponent>(install.Host))
            return;

        if (CanSwitch(install.Host))
            runtime.PowerGrant = Authorize(install.User, install.Host);

        if (runtime.PowerGrant == null)
            _popup.PopupEntity(Loc.GetString("gizmo-control-read-only"), install.Host, install.User);
    }

    private void OnControllerRemoved(Entity<GizmoEmbeddedComponent> ent, ref EntGotRemovedFromContainerMessage args)
    {
        if (args.Container.ID == "gizmo_control" && TryComp<GizmoRuntimeComponent>(ent, out var runtime))
            runtime.PowerGrant = null;
    }
}
