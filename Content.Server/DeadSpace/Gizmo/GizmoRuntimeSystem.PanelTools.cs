// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Access.Components;
using Content.Shared.ActionBlocker;
using Content.Shared.Buckle.Components;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.Examine;
using Content.Shared.Verbs;
using Robust.Shared.Utility;
using System.Linq;
using Robust.Shared.Player;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private ActionBlockerSystem _panelBlocker = default!;

    private bool Permitted(Device device, EntityUid user, string tag)
    {
        if (tag == "")
            return true;
        if (tag == "owner")
            return device.Comp.Operator == user;
        if (tag == "passenger")
            return TryComp<StrapComponent>(device, out var seat) && Enumerable.Contains(seat.BuckledEntities, user);
        return _idCard.TryFindIdCard(user, out var card) &&
            TryComp<AccessComponent>(card.Owner, out var access) && access.Enabled &&
            access.Tags.Any(t => t.ToString() == tag);
    }

    private static bool SlotName(string name) => name is "gizmo_in" or "gizmo_out" or "gizmo_aux" or "gizmo_disk";

    private string PanelEntity(Device device, EntityUid user, GizmoWidget element)
    {
        EntityUid? entity = null;
        if (element.Kind == "portrait")
        {
            if (Restricted(device, "people"))
                return "";
            if (element.Source == "self")
                entity = user;
            else if (element.Source == "passenger" && TryComp<StrapComponent>(device, out var chair) && chair.BuckledEntities.Count == 1)
                entity = chair.BuckledEntities.First();
            else if (element.Source == "target" && device.Comp.Target is { } target && !TerminatingOrDeleted(target) &&
                     !_container.IsEntityInContainer(target) && _examine.InRangeUnOccluded(user, target, 7f))
                entity = target;
        }
        else if (element.Kind == "slot" && GizmoWidget.IsBay(element.Source))
            entity = BayItem(device, element.Source);
        else if (SlotName(element.Source))
            entity = _itemSlots.GetItemOrNull(device, element.Source);
        return entity is { } uid && !TerminatingOrDeleted(uid) ? GetNetEntity(uid).ToString() : "";
    }

    internal bool TransferSlot(Device device, EntityUid user, GizmoWidget element, string expected)
    {
        if (element.Kind != "slot" || !TileOf(device, device) || device.Comp.Layout?.Inputs.GetValueOrDefault(element.Id) != element ||
            !Permitted(device, user, element.Access) || !InReach(user, device) || !_panelBlocker.CanInteract(user, device) || PanelEntity(device, user, element) != expected)
            return false;
        if (GizmoWidget.IsBay(element.Source))
            return TransferBay(device, user, element.Source);
        if (!SlotName(element.Source) || !_itemSlots.TryGetSlot(device, element.Source, out var slot))
            return false;
        return expected == ""
            ? _itemSlots.TryInsertFromHand(device, slot, user)
            : _itemSlots.TryEjectToHands(device, slot, user);
    }

    private static string ViewerValue(Viewer viewer, string name) =>
        viewer.Personal.TryGetValue(name, out var value) ? value : PanelValue(viewer.Device.Comp, name);

    private bool UpdateViewer(Viewer viewer, EntityUid user, GizmoLayout layout, EntityUid tile)
    {
        var device = viewer.Device;
        var last = viewer.Last;
        var changed = false;
        var permissionsChanged = false;
        void Set(string key, string value)
        {
            if (last.GetValueOrDefault(key) == value)
                return;
            last[key] = value;
            changed = true;
        }

        foreach (var tag in layout.AccessTags)
        {
            var allowed = Permitted(device, user, tag) ? "1" : "0";
            if (last.GetValueOrDefault("@" + tag) != allowed)
                permissionsChanged = true;
            Set("@" + tag, allowed);
        }
        if (permissionsChanged && viewer.Sent)
        {
            viewer.Revision = ++_revision;
            viewer.Sent = false;
            last.Clear();
            viewer.Personal.Clear();
            return UpdateViewer(viewer, user, layout, tile);
        }
        if (layout.Elements.Any(n => n.Kind is "camera" or "pilot"))
            Set("$camera", PanelCamera(tile, viewer, user) is { } robot ? GetNetEntity(robot).ToString() : "");
        if (layout.Elements.Any(n => n.Kind == "pilot" && n.Direct && Permitted(device, user, n.Access)))
            Set("$pilot", !viewer.Locked && ControlledRobot(device) is { } bot && CanDrive(bot, user) &&
                (!_pilots.TryGetValue(bot.Owner, out var current) || current == viewer.Control) ? "1" : "0");
        foreach (var element in layout.Elements)
        {
            if (element.Access != "" && last.GetValueOrDefault("@" + element.Access) != "1")
                continue;
            if (element.Kind == "ledger")
                Set("$ledger", Ledger(device, user));
            if (element.Binding != "")
                Set(element.Binding, ViewerValue(viewer, element.Binding));
            if (element.Kind is "portrait" or "slot" || element.Kind == "sprite" && SlotName(element.Source))
                Set("$" + element.Source, PanelEntity(device, user, element));
        }
        return changed;
    }

    [Dependency] private Content.Shared.Actions.SharedActionsSystem _shortcutActions = default!;

    private static SpriteSpecifier.Rsi ShortcutIcon(GizmoWidget item) =>
        new(new ResPath("/Textures/_DeadSpace/Objects/Gizmo/parts.rsi"), item.Source == "" ? "button" : item.Source);

    private bool ShortcutAccess(Device device, EntityUid user)
    {
        if (TerminatingOrDeleted(user) || TerminatingOrDeleted(device) || device.Comp.Tripped ||
            device.Comp.OutOfPower || device.Comp.Suspended || _itemSlots.GetItemOrNull(device, "gizmo_game") != null)
            return false;
        return HasComp<GizmoPanelComponent>(device)
            ? TileOf(device, device) && PanelAccess(device, user)
            : InReach(user, device);
    }

    private bool Available(Device device, EntityUid user, GizmoWidget item) =>
        Permitted(device, user, item.Access) && item.VisibleFor(k => PanelValue(device.Comp, k));

    private void ForgetAction(GizmoRuntimeComponent r, string id)
    {
        if (!r.Actions.Remove(id, out var action) || TerminatingOrDeleted(action))
            return;
        _shortcutActions.RemoveAction(action);
        QueueDel(action);
    }

    private void ClearShortcuts(GizmoRuntimeComponent r)
    {
        foreach (var id in r.Actions.Keys.ToArray())
            ForgetAction(r, id);
        r.ActionUser = null;
    }

    private void SyncShortcuts(Device device, TimeSpan now)
    {
        var r = device.Comp;
        r.NextShortcut = now + TimeSpan.FromSeconds(0.25);
        var candidate = TryComp<StrapComponent>(device, out var chair) && chair.BuckledEntities.Count == 1
            ? chair.BuckledEntities.First() : Holder(device);
        if (candidate is not { } user || !HasComp<ActorComponent>(user) ||
            !(_hands.IsHolding(user, device) || chair != null && Enumerable.Contains(chair.BuckledEntities, user)) || !ShortcutAccess(device, user))
        {
            if (r.ActionUser != null)
                ClearShortcuts(r);
            return;
        }
        if (user != r.ActionUser)
        {
            ClearShortcuts(r);
            r.ActionUser = user;
        }
        const string prototype = "ActionGizmoCommand";
        foreach (var item in r.Shortcuts)
        {
            if (!Available(device, user, item))
            {
                ForgetAction(r, item.Id);
                continue;
            }
            if (r.Actions.TryGetValue(item.Id, out var existing) && !TerminatingOrDeleted(existing))
                continue;
            if (_shortcutActions.AddAction(user, prototype, device) is not { } action)
                continue;
            _metadata.SetEntityName(action, item.Caption);
            _shortcutActions.SetIcon(action, ShortcutIcon(item));
            r.Actions[item.Id] = action;
        }
    }

    private void OnShortcut(EntityUid uid, GizmoRuntimeComponent r, GizmoShortcutEvent args)
    {
        if (args.Handled || args.Performer != r.ActionUser || r.Layout is not { } layout)
            return;
        foreach (var item in r.Shortcuts)
        {
            if (!r.Actions.TryGetValue(item.Id, out var action) || action != args.Action.Owner)
                continue;
            RunShortcut((uid, r), args.Performer, layout, item);
            args.Handled = true;
            return;
        }
    }

    private void PanelVerbs(Device device, EntityUid user, GetVerbsEvent<AlternativeVerb> args)
    {
        if (device.Comp.Layout is not { } layout || !ShortcutAccess(device, user))
            return;
        foreach (var item in layout.Elements)
        {
            if (item.Kind != "verb" || !Available(device, user, item))
                continue;
            args.Verbs.Add(new AlternativeVerb
            {
                Text = item.Caption,
                Icon = ShortcutIcon(item),
                Act = () => RunShortcut(device, user, layout, item),
            });
        }
    }

    private void RunShortcut(Device device, EntityUid user, GizmoLayout layout, GizmoWidget item)
    {
        if (!TryComp<GizmoRuntimeComponent>(device, out var live) || live != device.Comp || live.Layout != layout ||
            !ShortcutAccess(device, user) || !_panelBlocker.CanInteract(user, device) ||
            !Available(device, user, item) || !Ready(device, "shortcut", 0.2f))
            return;
        PanelClick(device, user, item.Id, "1");
    }

    private void PanelClick(Device device, EntityUid user, string id, string value, bool cancelled = false)
    {
        device.Comp.PanelUser = user;
        device.Comp.PanelInput = value;
        device.Comp.PanelCancelled = cancelled;
        try
        {
            Fire(device, GizmoEventKind.Click, id);
        }
        finally
        {
            device.Comp.PanelUser = null;
            device.Comp.PanelInput = "";
            device.Comp.PanelCancelled = false;
        }
    }

    private void PanelExamine(Device device, ExaminedEvent args)
    {
        if (device.Comp.Layout is not { } layout)
            return;
        foreach (var item in layout.Elements)
        {
            if (item.Kind != "inspect" || !Available(device, args.Examiner, item))
                continue;
            var value = item.Binding == "" ? "" : PanelValue(device.Comp, item.Binding);
            var stale = device.Comp.Tripped || device.Comp.OutOfPower || device.Comp.Suspended;
            args.PushMarkup(FormattedMessage.EscapeText((item.Caption + " " + item.Reading(value)).Trim() +
                (stale && item.Binding != "" ? " (" + Loc.GetString("gizmo-reading-stale") + ")" : "")));
        }
    }
}
