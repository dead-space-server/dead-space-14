// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.CartridgeLoader;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.PDA;
using Content.Shared.Verbs;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using Ev = Content.Shared.DeadSpace.Gizmo.Script.GizmoEventKind;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private CartridgeLoaderSystem _pdaLoader = default!;

    private bool CopyFirmware(Device target, GizmoBoardComponent from)
    {
        var r = target.Comp;
        if (from.Harmful || from.Source.Length is 0 or > GizmoGameCartridgeComponent.MaxSource ||
            from.Blocks.Length > GizmoTerminalComponent.MaxBlockText || !TryComp<GizmoBoardComponent>(r.Board, out var to) ||
            to == from || to.Harmful || r.HardwareChanged || r.Tripped || r.Suspended ||
            from.Interface != "" && !GizmoLayout.TryParse(from.Interface, out _, out _, r.Hardware.Contains("GraphicsCpu")))
            return false;
        var info = new List<GizmoTerminalPartInfo>();
        foreach (var (name, i) in r.Parts)
        {
            if (r.Net.Protos[i] is { } proto)
                info.Add(new GizmoTerminalPartInfo(name, proto.ID, proto.Role, r.Net.Powered[i] && (proto.Role is GizmoPartRole.Processor or GizmoPartRole.Battery || r.Net.LinkedToProcessor(i)), proto.Harmful));
        }
        var program = GizmoTerminalSystem.Compile(from.Source, info, out var issues);
        if (program.Harmful || issues.Count != 0 || !info.Exists(p => p.Linked && p.Role == GizmoPartRole.Processor))
            return false;
        if (to.Source.Length is > 0 and <= GizmoGameCartridgeComponent.MaxSource && to.Source != from.Source)
        {
            to.Versions.Add(to.Source);
            if (to.Versions.Count > 3)
                to.Versions.RemoveRange(0, to.Versions.Count - 3);
        }
        to.Source = from.Source;
        to.Blocks = from.Blocks;
        to.BackupUsed = false;
        if (from.Interface.Length > 0)
            to.Interface = from.Interface;
        Dirty(r.Board, to);
        r.UpdateSource = null;
        r.HardwareChanged = true;
        return true;
    }

    private void Presence(Device dev, TimeSpan now)
    {
        var r = dev.Comp;
        if (r.Monitored.Count == 0 || now < r.NextPeerCheck)
            return;
        r.NextPeerCheck = now + TimeSpan.FromSeconds(1);
        var grid = Transform(dev).GridUid;
        foreach (var (name, id) in r.Monitored)
        {
            if (grid != null && !Restricted(dev, "radio") && TryComp<GizmoRuntimeComponent>(id, out var peer) &&
                peer.Operator == r.Operator && !peer.Tripped && !peer.Suspended && !peer.OutOfPower &&
                peer.Channel == r.Channel && peer.Address == name && Transform(id).GridUid == grid &&
                !Restricted(id, "radio") && ServerOnGrid(grid))
                continue;
            Enqueue(dev, Ev.Event, "offline", "value", new V(name));
            r.Monitored.Remove(name);
        }
    }

    private bool Paired(Device dev, EntityUid user, EntityUid pda) =>
        dev.Comp.Operator == user && !dev.Comp.Suspended && !dev.Comp.Tripped && !dev.Comp.OutOfPower &&
        dev.Comp.Hardware.Contains("PdaLink") && !Restricted(dev, "radio") &&
        _inventory.TryGetSlotEntity(user, "id", out var pocket) && pocket == pda &&
        Transform(dev).MapID == Transform(user).MapID &&
        System.Numerics.Vector2.DistanceSquared(_transform.GetWorldPosition(user), _transform.GetWorldPosition(dev)) <= 100;

    private V PdaMessage(Device dev, string text)
    {
        if (dev.Comp.Operator is not { } user || TerminatingOrDeleted(user) || text.Length is < 1 or > 96 ||
            !GizmoLayout.PlainText(text) || text.Contains('[') || text.Contains(']') ||
            !_inventory.TryGetSlotEntity(user, "id", out var pocket) || pocket is not { } id ||
            !HasComp<PdaComponent>(id) || !Paired(dev, user, id) || !Ready(dev, "notify", 5))
            return V.Zero;
        _pdaLoader.SendNotification(id, "Gizmo " + dev.Comp.Address, text);
        return V.One;
    }

    private void PdaCommands(Entity<PdaComponent> pda, ref GetVerbsEvent<AlternativeVerb> args)
    {
        var user = args.User;
        if (!args.CanAccess || !args.CanInteract || !_inventory.TryGetSlotEntity(user, "id", out var pocket) || pocket != pda.Owner)
            return;
        foreach (var unit in _lookup.GetEntitiesInRange<GizmoRuntimeComponent>(Transform(user).Coordinates, 10)
            .Where(x => Paired(x, user, pda.Owner) && x.Comp.Vm?.Has(Ev.Event, "pda") == true).Take(8))
        {
            var id = unit.Owner;
            args.Verbs.Add(new AlternativeVerb
            {
                Text = "Gizmo " + unit.Comp.Address + " / " + Name(id),
                Act = () =>
                {
                    if (!TryComp<Robust.Shared.Player.ActorComponent>(user, out var actor) ||
                        !TryComp<GizmoRuntimeComponent>(id, out var live) || !Paired((id, live), user, pda.Owner))
                        return;
                    _dialog.OpenDialog<string>(actor.PlayerSession, "Gizmo " + live.Address, Loc.GetString("gizmo-pda-prompt"), text =>
                    {
                        if (text.Length is < 1 or > 96 || !GizmoLayout.PlainText(text) ||
                            !TryComp<GizmoRuntimeComponent>(id, out var current) || current != live ||
                            !Paired((id, current), user, pda.Owner) || !Ready((id, current), "pda", 0.5f))
                            return;
                        Enqueue(id, Ev.Event, "pda", "value", new V(text), user, fromOperator: true);
                    }, () => {});
                },
            });
        }
    }
}
