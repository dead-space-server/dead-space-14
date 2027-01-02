// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Power.Components;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Storage.Components;
using Content.Shared.Verbs;
using Robust.Shared.Audio;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private Content.Server.Kitchen.EntitySystems.MicrowaveSystem _microwave = default!;

    private void SorterInput(Device dev, GizmoCaseComponent body)
    {
        if (MetaData(dev).EntityPrototype?.ID != "GizmoCaseSorter" || !dev.Comp.IntakeOpen || body.Locked ||
            Restricted(dev, "arm") || !Transform(dev).Anchored || Cargo(dev) != null ||
            !TryComp<ApcPowerReceiverComponent>(dev, out var power) || !power.Powered ||
            !Ready(dev, "feed", 0.5f) || !Module(dev, Role.Intake, out _) || !SpendGlobal(ref _scansRemaining))
            return;
        if (At(dev, Transform(dev).Coordinates, Loose) is { } item &&
            (dev.Comp.Filter == "" || MetaData(item).EntityPrototype?.ID == dev.Comp.Filter))
            StoreAndNotify(dev, item);
    }

    private V Divert(Device dev, string side)
    {
        var index = Array.IndexOf(Directions, side);
        if (index < 0 || MetaData(dev).EntityPrototype?.ID != "GizmoCaseSorter" || !Transform(dev).Anchored ||
            !TryComp<ApcPowerReceiverComponent>(dev, out var power) || !power.Powered || !Module(dev, Role.Intake, out _) ||
            Restricted(dev, "arm") || Comp<GizmoCaseComponent>(dev).Locked || !Ready(dev, "divert", 0.4f) ||
            Cargo(dev) is not { } item)
            return V.Zero;
        var pos = Facing(dev, index);
        if (At(dev, pos, Loose) != null || _interact.UnobstructedDistance(_transform.GetMapCoordinates(dev), _transform.ToMapCoordinates(pos),
            predicate: other => other == dev.Owner) < 0.85f)
            return V.Zero;
        return Flag(ReleaseCargo(dev, item, pos));
    }

    private V Alarm(Device dev, bool on)
    {
        if (MetaData(dev).EntityPrototype?.ID != "GizmoCaseAlarm" || !Transform(dev).Anchored || !Ready(dev, "alarm-light", 0.5f))
            return V.Zero;
        var body = Comp<GizmoCaseComponent>(dev);
        _light.SetEnabled(dev, on);
        if (on && body.VolumeLimit > 0 && !Restricted(dev, "audio") && Ready(dev, "alarm-sound", 3f) && SpendGlobal(ref _signalsRemaining))
            _audio.PlayPvs(body.BeepSound, dev, AudioParams.Default.WithVolume(Volume(body)));
        return V.One;
    }

    private void UnloadDock(Device dev, EntityUid dock)
    {
        if (Restricted(dev, "arm") || Comp<GizmoCaseComponent>(dev).Locked ||
            !TryComp<EntityStorageComponent>(dock, out var bay) || !bay.Contents.Contains(dev.Owner))
            return;
        foreach (var bin in Compartments(dev).Where(c => c.ID != ToolRack))
        {
            foreach (var item in bin.ContainedEntities.ToArray())
                ReleaseCargo(dev, item, Transform(dock).Coordinates);
        }
    }

    private void DockVerbs(Entity<GizmoDockComponent> dock, ref GetVerbsEvent<AlternativeVerb> args)
    {
        var user = args.User;
        if (!args.CanAccess || !args.CanInteract || !TryComp<EntityStorageComponent>(dock, out var storage) ||
            storage.Contents.ContainedEntities.Count == 0)
            return;
        var id = storage.Contents.ContainedEntities.First();
        if (!TryComp<GizmoCaseComponent>(id, out var body) || !TryComp<GizmoRuntimeComponent>(id, out var runtime))
            return;
        bool CanService() => !TerminatingOrDeleted(dock) && !TerminatingOrDeleted(user) && InReach(user, dock) &&
            TryComp<ApcPowerReceiverComponent>(dock, out var power) && power.Powered && storage.Contents.Contains(id) &&
            TryComp<GizmoRuntimeComponent>(id, out var live) && live == runtime && runtime.Operator == user;
        if (!CanService())
            return;
        var verbs = args.Verbs;
        void Offer(string key, Action action)
        {
            verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString(key),
                Act = () =>
                {
                    if (CanService())
                        action();
                },
            });
        }
        Offer("gizmo-dock-check", () => DiagnoseRobot((id, body), user));
        Offer("gizmo-dock-unload", () => UnloadDock((id, runtime), dock.Owner));
        if (!_hands.TryGetActiveItem(user, out var held) || held is not { } spare ||
            !TryComp<GizmoBoardComponent>(spare, out var replacement) || replacement.Stage != GizmoBoardStage.Soldered ||
            replacement.Harmful)
            return;
        Offer("gizmo-dock-flash", () =>
        {
            if (_hands.IsHolding(user, spare) && CopyFirmware((id, runtime), replacement))
                _popup.PopupEntity(Loc.GetString("gizmo-config-ok"), dock, user);
        });
        if (replacement.MaxParts > body.MaxBoard || body.Locked)
            return;
        Offer("gizmo-dock-swap", () =>
        {
            if (body.Locked || !_hands.IsHolding(user, spare) || replacement.Harmful ||
                !_itemSlots.TryEject(id, body.BoardSlot, user, out var old))
                return;
            if (!_itemSlots.TryInsert(id, body.BoardSlot, spare, user))
                _itemSlots.TryInsert(id, body.BoardSlot, old.Value, user);
            else
                _hands.TryPickupAnyHand(user, old.Value);
        });
    }
}
