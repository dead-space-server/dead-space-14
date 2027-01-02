// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.DoAfter;
using Content.Shared.Hands.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Verbs;
using Robust.Shared.Containers;

using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;
using Ev = Content.Shared.DeadSpace.Gizmo.Script.GizmoEventKind;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{

    [Dependency] private SharedDoAfterSystem _jobs = default!;
    [Dependency] private SharedVerbSystem _verbs = default!;
    [Dependency] private SharedBuckleSystem _buckle = default!;

    private const string DaughterSlot = "gizmo_child";

    private void DaughterVerbs(Entity<GizmoCaseComponent> ent, EntityUid user, GetVerbsEvent<AlternativeVerb> args)
    {
        bool Service() => InReach(user, ent) && !ent.Comp.Locked && _caseAccess.IsOpenFor(ent.Comp, user);
        if (!Service())
            return;
        if (!TryComp<GizmoRuntimeComponent>(ent, out var host))
            return;
        if (Attached(host.Board, DaughterSlot) is { } socket)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("gizmo-detach-board"),
                Act = () =>
                {
                    if (Service() && Attached(host.Board, DaughterSlot) == socket)
                        ReleaseSocket(host.Board, user);
                },
            });
            return;
        }
        if (Attached(ent, DaughterSlot) is { } current)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("gizmo-detach-board"),
                Act = () =>
                {
                    if (Service() && Attached(ent, DaughterSlot) == current && _container.TryGetContainer(ent, DaughterSlot, out var slot) &&
                        _container.Remove(current, slot))
                        _hands.TryPickupAnyHand(user, current);
                },
            });
            return;
        }
        if (_hands.GetActiveItem(user) is not { } item || item == ent.Owner)
            return;
        if (HasComp<GizmoBoardComponent>(item))
        {
            if (FitsSocket(ent, user, item))
                args.Verbs.Add(new AlternativeVerb
                {
                    Text = Loc.GetString("gizmo-attach-board"),
                    Act = () =>
                    {
                        if (Service() && FitsSocket(ent, user, item))
                            ConnectSocket(ent.Owner, user, item);
                    },
                });
            return;
        }
        bool Fits() => Service() && TryComp<GizmoRuntimeComponent>(ent, out var root) &&
            root.Operator == user && root.Hardware.Contains("SubBoard") &&
            Attached(ent, DaughterSlot) == null && _hands.GetActiveItem(user) == item &&
            TryComp<GizmoRuntimeComponent>(item, out var child) && child.Operator == user &&
            !child.Hardware.Contains("SubBoard") && Kind(item) == GizmoCaseKind.Handheld &&
            Attached(item, DaughterSlot) == null && Attached(Transform(ent).ParentUid, DaughterSlot) != ent.Owner;
        if (!Fits())
            return;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("gizmo-attach-board"),
            Act = () =>
            {
                if (Fits())
                    _hands.TryDropIntoContainer(user, item, _container.EnsureContainer<ContainerSlot>(ent, DaughterSlot));
            },
        });
    }

    private bool FitsSocket(EntityUid parent, EntityUid user, EntityUid item)
    {
        return TryComp<GizmoRuntimeComponent>(parent, out var host) && host.Operator == user &&
            host.Hardware.Contains("SubBoard") && Attached(parent, DaughterSlot) == null &&
            Attached(host.Board, DaughterSlot) == null && _hands.GetActiveItem(user) == item &&
            TryComp<GizmoBoardComponent>(item, out var board) && board.Stage == GizmoBoardStage.Soldered &&
            board.MaxParts <= 8 && !board.Harmful && board.Layout.Parts.All(part => part.Part != "SubBoard");
    }

    private void ConnectSocket(EntityUid parent, EntityUid user, EntityUid item)
    {
        var host = Comp<GizmoRuntimeComponent>(parent);
        var socket = SpawnAtPosition("GizmoDaughterSocket", Transform(parent).Coordinates);
        if (!_container.Insert(socket, _container.EnsureContainer<ContainerSlot>(host.Board, DaughterSlot)))
        {
            QueueDel(socket);
            return;
        }
        if (!_itemSlots.TryInsert(socket, Comp<GizmoCaseComponent>(socket).BoardSlot, item, user) ||
            !TryComp<GizmoRuntimeComponent>(socket, out var live))
        {
            ReleaseSocket(host.Board, user);
            return;
        }
        live.Operator = user;
    }

    private void ReleaseSocket(EntityUid board, EntityUid? user = null)
    {
        if (!Exists(board) || Attached(board, DaughterSlot) is not { } socket || TerminatingOrDeleted(socket) ||
            MetaData(socket).EntityPrototype?.ID != "GizmoDaughterSocket")
            return;
        if (_container.TryGetContainer(socket, Comp<GizmoCaseComponent>(socket).BoardSlot, out var slot) &&
            slot.ContainedEntities.FirstOrDefault() is { } item && item.IsValid())
        {
            if (!_container.Remove(item, slot, destination: _transform.GetMoverCoordinates(board)))
                return;
            if (user is { } who)
                _hands.TryPickupAnyHand(who, item);
        }
        QueueDel(socket);
    }

    private V ChildCall(Device dev, string key, V value)
    {
        var down = dev.Comp.Hardware.Contains("SubBoard");
        var parent = down ? dev.Owner : Transform(dev).ParentUid;
        if (!down && HasComp<GizmoBoardComponent>(parent))
            parent = Transform(parent).ParentUid;
        if (!TryComp<GizmoRuntimeComponent>(parent, out var root) || !root.Hardware.Contains("SubBoard") ||
            (Attached(parent, DaughterSlot) ?? Attached(root.Board, DaughterSlot)) is not { } child || !down && child != dev.Owner ||
            !TryComp<GizmoRuntimeComponent>(child, out var sub) || sub.Hardware.Contains("SubBoard") ||
            root.Operator == null || root.Operator != sub.Operator || sub.Tripped || root.Tripped ||
            Restricted(parent, "radio") || Restricted(child, "radio") || root.OutOfPower || root.Suspended)
            return V.Zero;
        if (key == "")
            return V.One;
        var target = down ? child : parent;
        var receiver = down ? sub : root;
        if (key.Length > 24 || value.List != null || value.Object != null || value.Group != null ||
            !Ready(dev, "child", 0.25f) || receiver.Vm?.Has(Ev.Event, key) != true || !SpendGlobal(ref _signalsRemaining))
            return V.Zero;
        var before = receiver.Queued;
        Enqueue(target, Ev.Event, key, "payload", value, sender: dev.Comp.Address);
        return Flag(receiver.Queued > before);
    }

    private bool Restricted(EntityUid uid, string key) =>
        TryComp<GizmoCaseComponent>(uid, out var c) && c.Denied.Contains(key);

    private void AddOffer(EntityUid uid, EntityUid user, GetVerbsEvent<AlternativeVerb> args)
    {
        if (!TryComp<GizmoRuntimeComponent>(uid, out var r) || !CanRespond())
            return;

        bool CanRespond() => r.OfferedTo == user && r.OfferEnd > _timing.CurTime &&
            r.OfferedItem is { } held && Held(uid) == held && InReach(uid, user) &&
            !Restricted(uid, "people") && !Restricted(uid, "arm") && !PilotedByMind(uid) &&
            !r.Tripped && r.ArmAction == "" && r.ArmWork == null;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("gizmo-reject-item"),
            Act = () =>
            {
                if (!TryComp<GizmoRuntimeComponent>(uid, out var current) || current != r || !CanRespond())
                    return;
                r.OfferedTo = null;
                Enqueue(uid, Ev.Event, "declined", subject: user);
            },
        });
        if (!_hands.TryGetEmptyHand(user, out _))
            return;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("gizmo-accept-item"),
            Act = () =>
            {
                if (!TryComp<GizmoRuntimeComponent>(uid, out var current) || current != r ||
                    !CanRespond() || !_hands.TryGetEmptyHand(user, out _) || r.OfferedItem is not { } item || !_hands.TryDrop(uid, item))
                    return;
                r.OfferedTo = null;
                if (_hands.TryPickupAnyHand(user, item))
                    Enqueue(uid, Ev.Event, "accepted", subject: user);
                else
                    _hands.TryPickup(uid, item, RobotHand);
            },
        });
    }

    private V? InteractionCall(Device dev, string command, V[] args)
    {
        if (command is not ("touch" or "alternate" or "actions" or "verb" or "cancel" or "equip" or
            "bay" or "strap" or "unstrap" or "hitch" or "unhitch" or "offer"))
            return null;
        var r = dev.Comp;
        var body = Comp<GizmoCaseComponent>(dev);
        if (PilotedByMind(dev) || !Operational(dev, body) || body.Deploys != null || Restricted(dev, "arm"))
            return V.Zero;
        if (command == "cancel")
        {
            if (r.ArmWork is { } job)
                _jobs.Cancel(job.Id);
            else if (r.ArmAction != "")
            {
                r.ArmAction = "";
                ArmResult(dev, body, "cancel", "INTERRUPTED");
            }
            else
                return V.Zero;
            return V.One;
        }
        if (r.ArmWork != null || r.ArmAction != "")
            return V.Zero;
        if (command is "hitch" or "unhitch")
        {
            if (!Module(dev, Role.Puller, out var puller) || !Ready(dev, "hitch", 0.6f) ||
                !TryComp<PullerComponent>(dev, out var towing) ||
                (command == "hitch" && (r.Target is not { } trailer || TerminatingOrDeleted(trailer) || MetaData(trailer).EntityPrototype?.ID != "GizmoTrailer")))
                return V.Zero;
            Pull(dev, puller, command == "hitch");
            return Flag(command == "hitch" ? towing.Pulling == r.Target : towing.Pulling == null);
        }
        if (!Module(dev, Role.Arm, out var part))
            return V.Zero;
        var name = args.ElementAtOrDefault(0).ToString();
        if (command == "bay")
        {
            if (args.Length > 0 && !body.Locked)
            {
                if (ManagedBay(r, name) || name.Length > 20 || !name.All(c => char.IsLetterOrDigit(c) || c == '_'))
                    return V.Zero;
                if (name != "" && !(name == "tools" && r.Hardware.Contains("ToolDrive")))
                {
                    if (body.Compartments.Count >= 4 && !body.Compartments.ContainsKey(name))
                        return V.Zero;
                    var size = args.Length > 1 ? Math.Clamp((int) args[1].AsNumber(), 1, Capacity(dev)) :
                        body.Compartments.GetValueOrDefault(name, Capacity(dev));
                    if (_container.TryGetContainer(dev, BinPrefix + name, out var oldBin) && oldBin.ContainedEntities.Count > size)
                        return V.Zero;
                    body.Compartments[name] = size;
                }
                r.SelectedBin = name;
            }
            return new V(r.SelectedBin);
        }
        if (!Ready(dev, "hand", command == "actions" ? 0.2f : Math.Max(0.35f, body.ArmSeconds)))
            return V.Zero;
        if (command == "equip")
        {
            var rack = r.Hardware.Contains("ToolDrive");
            if (body.Locked || name.Length == 0 || !_container.TryGetContainer(dev, rack ? ToolRack : ActiveBin(dev), out var bin))
                return V.Zero;
            var old = Held(dev);
            if (old is { } hand && MetaData(hand).EntityPrototype?.ID == name)
                return V.One;
            var tool = bin.ContainedEntities.FirstOrDefault(e =>
                string.Equals(MetaData(e).EntityPrototype?.ID, name, StringComparison.OrdinalIgnoreCase) && Loose(e));
            if (rack && old is { } stored && !HasComp<Content.Shared.Tools.Components.ToolComponent>(stored))
                return V.Zero;
            if (tool == default || old is { } item && (!Loose(item) || !_hands.TryDropIntoContainer(dev.Owner, item, bin)))
                return V.Zero;
            if (_hands.TryPickup(dev, tool, RobotHand))
                return V.One;
            if (old is { } restore)
                _hands.TryPickup(dev, restore, RobotHand);
            return V.Zero;
        }
        if ((args.ElementAtOrDefault(0).Object ?? r.Target) is not { } id || id == dev.Owner ||
            TerminatingOrDeleted(id) || _container.IsEntityInContainer(id) || !InReach(dev, id) ||
            Restricted(dev, "people") && HasComp<MobStateComponent>(id))
            return V.Zero;
        if (command == "offer")
        {
            if (Held(dev) is not { } held || !HasComp<HandsComponent>(id) || !Ready(dev, "offer", 3))
                return V.Zero;
            r.OfferedTo = id;
            r.OfferedItem = held;
            r.OfferEnd = _timing.CurTime + TimeSpan.FromSeconds(10);
            _popup.PopupEntity(Loc.GetString("gizmo-offer-item", ("item", held)), dev, id);
            return V.One;
        }
        if (Restricted(dev, "station") && !HasComp<Content.Shared.Item.ItemComponent>(id) ||
            Restricted(dev, "weapons") && HasComp<MobStateComponent>(id))
            return V.Zero;
        var marker = _jobs.GizmoMarker(dev);
        switch (command)
        {
            case "strap":
            case "unstrap":
                if (!TryComp<BuckleComponent>(id, out var passenger) || Restricted(dev, "people") ||
                    !HasComp<StrapComponent>(dev) || !_mobState.IsIncapacitated(id) ||
                    (command == "strap" ? passenger.Buckled : passenger.BuckledTo != dev.Owner))
                    return V.Zero;
                return Flag(command == "strap" ? _buckle.TryBuckle(id, dev.Owner, dev.Owner, popup: false) :
                    _buckle.TryUnbuckle(id, dev.Owner, popup: false));
            case "touch":
                if (Held(dev) != null)
                    return V.Zero;
                _interact.InteractHand(dev, id);
                break;
            case "alternate":
                if (!_interact.AltInteract(dev, id))
                    return V.Zero;
                break;
            default:
                if (HasComp<MobStateComponent>(id) || HasComp<GizmoCaseComponent>(id))
                    return V.Zero;
                var verbs = _verbs.GetLocalVerbs(id, dev.Owner, typeof(InteractionVerb))
                    .Concat(_verbs.GetLocalVerbs(id, dev.Owner, typeof(AlternativeVerb)))
                    .Where(v => !v.Disabled && !v.ConfirmationPopup && v.Text.Length is > 0 and <= 60).Take(16).ToArray();
                if (command == "actions")
                {
                    if (verbs.Length == 0)
                        return V.Zero;
                    var names = new GizmoArray(verbs.Length, 0, 1);
                    for (var i = 0; i < verbs.Length; i++)
                        names.Cells[i] = new V(verbs[i].Text);
                    return new V(names);
                }
                if (verbs.FirstOrDefault(v => v.Text == name) is not { } verb)
                    return V.Zero;
                _verbs.ExecuteVerb(verb, dev.Owner, id);
                break;
        }
        if (!TerminatingOrDeleted(dev) && _jobs.GizmoStarted(dev, marker) is { } work)
        {
            r.ArmWork = work;
            r.WorkAction = command;
            r.ArmName = part;
        }
        return V.One;
    }
}
