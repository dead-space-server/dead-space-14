// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.Hands;
using Content.Shared.Examine;
using Content.Shared.Light;
using Content.Shared.Light.Components;
using Content.Shared.Storage;
using Robust.Shared.Containers;
using Content.Shared.Inventory.Events;
using Robust.Shared.Player;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using Ev = Content.Shared.DeadSpace.Gizmo.Script.GizmoEventKind;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Server.DeadSpace.Gizmo;

public readonly record struct GizmoExpression(EntityUid User, string Text);

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private SharedHandheldLightSystem _handheld = default!;

    private void InitializeInteractions()
    {
        SubscribeLocalEvent<GizmoHostComponent, ExaminedEvent>(InspectHost);
        SubscribeLocalEvent<GizmoHostComponent, EntInsertedIntoContainerMessage>((Entity<GizmoHostComponent> host, ref EntInsertedIntoContainerMessage ev) =>
            HostChange(host, ev.Entity, ev.Container.ID, "insert"));
        SubscribeLocalEvent<GizmoHostComponent, EntRemovedFromContainerMessage>((Entity<GizmoHostComponent> host, ref EntRemovedFromContainerMessage ev) =>
            HostChange(host, ev.Entity, ev.Container.ID, "remove"));
        SubscribeLocalEvent<GizmoHostComponent, GotEquippedHandEvent>((Entity<GizmoHostComponent> host, ref GotEquippedHandEvent ev) =>
            HostChange(host, host.Owner, "", "pickup", ev.User));
        SubscribeLocalEvent<GizmoHostComponent, GotUnequippedHandEvent>((Entity<GizmoHostComponent> host, ref GotUnequippedHandEvent ev) =>
            HostChange(host, host.Owner, "", "drop", ev.User));
        SubscribeLocalEvent<GizmoRuntimeComponent, GotEquippedHandEvent>((Entity<GizmoRuntimeComponent> ent, ref GotEquippedHandEvent ev) =>
            Interaction(ent.Owner, "pickup", ev.User));
        SubscribeLocalEvent<GizmoRuntimeComponent, GotUnequippedHandEvent>((Entity<GizmoRuntimeComponent> ent, ref GotUnequippedHandEvent ev) =>
        {
            ClearShortcuts(ent.Comp);
            Interaction(ent.Owner, "drop", ev.User);
        });
        SubscribeLocalEvent<GizmoRuntimeComponent, GotEquippedEvent>((uid, _, ev) => Interaction(uid, "equip", ev.Equipee));
        SubscribeLocalEvent<GizmoRuntimeComponent, GotUnequippedEvent>((uid, _, ev) => Interaction(uid, "unequip", ev.Equipee));
        SubscribeLocalEvent<GizmoExpression>(OnExpression);
    }

    private void HostChange(EntityUid host, EntityUid item, string slot, string verb, EntityUid? user = null)
    {
        if (slot != "gizmo_control" && _itemSlots.GetItemOrNull(host, "gizmo_control") is { } controller &&
            TryComp<GizmoRuntimeComponent>(controller, out var r) && r.Roles.ContainsKey(Role.Usb) &&
            !Restricted(controller, "station"))
            Interaction(controller, verb, user, item, slot);
    }

    private void InspectHost(EntityUid uid, GizmoHostComponent _, ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || _itemSlots.GetItemOrNull(uid, "gizmo_control") is not { } controller ||
            !TryComp<GizmoRuntimeComponent>(controller, out var r) || !r.Roles.ContainsKey(Role.Usb) || Restricted(controller, "station"))
            return;
        PanelExamine((controller, r), args);
        Interaction(controller, "examine", args.Examiner, uid);
    }

    private EntityUid? ItemHost(EntityUid controller)
    {
        if (!HasComp<GizmoEmbeddedComponent>(controller) || Restricted(controller, "station") ||
            !_container.TryGetContainingContainer((controller, null, null), out var slot) ||
            slot.ID != "gizmo_control" || !HasComp<GizmoHostComponent>(slot.Owner))
            return null;
        return slot.Owner;
    }

    private V HostReading(EntityUid host, string field)
    {
        if (field == "name")
            return new V(Name(host));
        if (field == "held")
            return Flag(Holder(host) is { } holder && _hands.IsHolding(holder, host));
        if (TryComp<HandheldLightComponent>(host, out var light))
            return field == "charge" ? new V(light.Level ?? 0) : Flag(light.Activated);
        if (!TryComp<StorageComponent>(host, out var bag))
            return V.Zero;
        if (field == "count")
            return new V(bag.Container.ContainedEntities.Count);
        if (field.StartsWith("count:", StringComparison.Ordinal))
            return new V(bag.Container.ContainedEntities.Count(e =>
                string.Equals(Prototype(e)?.ID, field[6..], StringComparison.OrdinalIgnoreCase)));
        return V.Zero;
    }

    private bool ControlHost(Device device, bool on)
    {
        if (ItemHost(device) is not { } host)
            return false;
        if (!TryComp<HandheldLightComponent>(host, out var light) || light.Activated == on ||
            !Ready(device, "usb", 0.5f))
            return true;
        if (!on)
            _handheld.TurnOff((host, light));
        else if (Holder(host) is { } user && _hands.IsHolding(user, host))
            _handheld.TurnOn(user, (host, light));
        return true;
    }

    private void OnExpression(GizmoExpression ev)
    {
        if (!HasComp<ActorComponent>(ev.User) || _container.IsEntityInContainer(ev.User))
            return;
        var count = 0;
        foreach (var device in _lookup.GetEntitiesInRange<GizmoRuntimeComponent>(Transform(ev.User).Coordinates, 6f))
        {
            if (device.Owner == ev.User || device.Comp.Vm?.Has(Ev.Event, "emote") != true ||
                _container.IsEntityInContainer(device.Owner) || Restricted(device, "people") ||
                !(Module(device, Role.ViewSensor, out _) || device.Comp.Hardware.Contains("Photo")) ||
                !_examine.InRangeUnOccluded(device.Owner, ev.User, 6f) || !Ready(device, "see-emote", 0.4f))
                continue;
            Interaction(device.Owner, "emote", ev.User, value: ev.Text);
            if (++count == 16)
                break;
        }
    }

    private void Interaction(EntityUid uid, string name, EntityUid? user = null, EntityUid? item = null, string value = "")
    {
        if (!TryComp<GizmoRuntimeComponent>(uid, out var r) || r.Vm?.Has(Ev.Event, name) != true)
            return;
        if (user != null && Restricted(uid, "people"))
            user = null;
        Enqueue(uid, Ev.Event, name, "value", new V(value), actor: user, held: item);
    }

    private static bool Wake(GizmoRuntimeComponent r, Ev kind, string target)
    {
        if (r.WakeOn == null)
            return true;
        if (!r.WakeOn.Contains(kind.ToString().ToLowerInvariant()) && !r.WakeOn.Contains(target))
            return false;
        r.WakeOn = null;
        return true;
    }

    private static V Sleep(GizmoRuntimeComponent r, string when)
    {
        if (when is "" or "off")
        {
            r.WakeOn = null;
            return V.One;
        }
        var triggers = when.ToLowerInvariant().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (triggers.Length is 0 or > 12 || triggers.All(n => n is "start" or "tick") || triggers.Any(n => n.Length > 24 || !n.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')) ||
            r.Drive != GizmoDriveMode.Stop || r.Flying || r.Score != null || r.ArmAction != "" || r.Vm?.NeedsClock == true)
            return V.Zero;
        r.WakeOn = triggers.ToHashSet(StringComparer.Ordinal);
        return V.One;
    }

    private V Notify(Device device, string sound, V delay, V level)
    {
        if (!SoundBank.ContainsKey(sound) || !Module(device, Role.SoundBank, out _) ||
            Restricted(device, "audio") || device.Comp.Tones.Count > 0 ||
            device.Comp.NextTone > _timing.CurTime || !TryComp<GizmoCaseComponent>(device, out var body) ||
            body.VolumeLimit <= 0 || !Ready(device, "notify-" + sound, (float) Math.Clamp(delay.AsNumber(), 0.5, 120)))
            return V.Zero;
        var gain = (float) Math.Clamp(level.AsNumber(), 0, 100);
        if (gain <= 0)
            return V.Zero;
        device.Comp.NextTone = _timing.CurTime + TimeSpan.FromSeconds(0.5);
        _audio.PlayPvs(SoundBank[sound], device, Robust.Shared.Audio.AudioParams.Default.WithVolume(Volume(body) + 20f * MathF.Log10(gain / 100f)));
        return V.One;
    }
}
