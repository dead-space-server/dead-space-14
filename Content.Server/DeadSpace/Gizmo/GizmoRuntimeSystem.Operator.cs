// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.Radio;
using Content.Server.Radio.EntitySystems;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Pointing;
using Content.Shared.Mobs.Components;
using Robust.Shared.Map;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Pointing;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Storage.Components;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using Ev = Content.Shared.DeadSpace.Gizmo.Script.GizmoEventKind;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private RadioSystem _stationRadio = default!;

    private void InitializeOperatorModules()
    {
        SubscribeLocalEvent<MobStateComponent, AfterPointedAtEvent>(OnOperatorPoint);
        SubscribeLocalEvent<MobStateComponent, AfterPointedAtTileEvent>(OnOperatorTile);
        SubscribeLocalEvent<GizmoRuntimeComponent, RadioReceiveEvent>(OnStationMessage);
        SubscribeLocalEvent<GizmoRuntimeComponent, EncryptionChannelsChangedEvent>(OnRadioKeysChanged);
    }

    private void OnOperatorPoint(Entity<MobStateComponent> user, ref AfterPointedAtEvent args)
    {
        var target = args.Pointed;
        if (TerminatingOrDeleted(target) || _container.IsEntityInContainer(target))
            return;

        RecordPoint(user.Owner, target, _transform.GetMoverCoordinates(target));
    }

    private void OnOperatorTile(Entity<MobStateComponent> user, ref AfterPointedAtTileEvent args)
    {
        RecordPoint(user.Owner, null, args.Position);
    }

    private void RecordPoint(EntityUid user, EntityUid? target, EntityCoordinates position)
    {
        var query = EntityQueryEnumerator<GizmoRuntimeComponent, GizmoCaseComponent>();
        while (query.MoveNext(out var uid, out var runtime, out var body))
        {
            if (runtime.Operator != user || !runtime.Roles.TryGetValue(Role.Pointer, out var pointers) ||
                runtime.Tripped || !Operational(uid, body) || !InPointRange(uid, user) || !PointInRange(uid, position))
                continue;

            foreach (var pointer in pointers)
            {
                if (!runtime.Net.LinkedToProcessor(runtime.Parts[pointer]) || !Usable((uid, runtime), pointer, out _))
                    continue;

                runtime.Pointed = target;
                runtime.PointLocation = position;
                Enqueue(uid, Ev.Point, pointer, "pointed", new V(target is { } item ? Name(item) : ""), target, position: position);
            }
        }
    }

    private bool InPointRange(EntityUid uid, EntityUid target) =>
        Transform(uid).MapID == Transform(target).MapID &&
        Vector2.DistanceSquared(_transform.GetWorldPosition(uid), _transform.GetWorldPosition(target)) <= 15f * 15f;

    private bool PointInRange(EntityUid uid, EntityCoordinates position) =>
        position.IsValid(EntityManager) && _transform.GetMapCoordinates(uid).InRange(_transform.ToMapCoordinates(position), 15f);

    private V ReadPoint(Device ent, string field)
    {
        if (field == "tile")
            return Flag(ent.Comp.Pointed == null && ent.Comp.PointLocation is { } point && PointInRange(ent.Owner, point));
        if (ent.Comp.Pointed is not { } target || TerminatingOrDeleted(target) ||
            _container.IsEntityInContainer(target) || !InPointRange(ent.Owner, target))
            return field is "name" or "id" ? new V("") : V.Zero;

        return field switch
        {
            "id" => new V(MetaData(target).EntityPrototype?.ID ?? ""),
            "name" => new V(Name(target)),
            "distance" => new V(Vector2.Distance(_transform.GetWorldPosition(ent), _transform.GetWorldPosition(target))),
            "storage" => Flag(HasComp<EntityStorageComponent>(target)),
            "pullable" => Flag(HasComp<PullableComponent>(target) && !Transform(target).Anchored &&
                _pulling.GetPuller(target) == null),
            _ => V.One,
        };
    }

    private void StartStationRadio(Device ent)
    {
        var r = ent.Comp;
        if (!r.Roles.ContainsKey(Role.StationRadio))
            return;

        r.AddedRadio = !HasComp<ActiveRadioComponent>(ent);
        r.AddedKeyHolder = !HasComp<EncryptionKeyHolderComponent>(ent);
        EnsureComp<ActiveRadioComponent>(ent);
        var holder = EnsureComp<EncryptionKeyHolderComponent>(ent);
        RefreshStationChannels(ent, holder);
    }

    private void OnRadioKeysChanged(EntityUid uid, GizmoRuntimeComponent runtime, EncryptionChannelsChangedEvent args)
    {
        if (runtime.Roles.ContainsKey(Role.StationRadio))
            RefreshStationChannels((uid, runtime), args.Component);
    }

    private void RefreshStationChannels(Device ent, EncryptionKeyHolderComponent holder)
    {
        if (!TryComp<ActiveRadioComponent>(ent, out var radio))
            return;

        foreach (var channel in ent.Comp.ExtraChannels)
            radio.Channels.Remove(channel);
        ent.Comp.ExtraChannels.Clear();
        foreach (var channel in holder.Channels)
        {
            if (radio.Channels.Add(channel))
                ent.Comp.ExtraChannels.Add(channel.Id);
        }
    }

    private void StopOperatorModules(Device ent)
    {
        if (ent.Comp.AddedPuller)
        {
            if (_pulling.GetPulling(ent) is { } pulled && TryComp<PullableComponent>(pulled, out var pullable))
                _pulling.TryStopPull(pulled, pullable, ent);
            RemComp<PullerComponent>(ent);
        }

        if (!ent.Comp.Roles.ContainsKey(Role.StationRadio))
            return;
        if (ent.Comp.AddedKeyHolder && TryComp<EncryptionKeyHolderComponent>(ent, out var keys))
        {
            _container.EmptyContainer(keys.KeyContainer);
            RemComp<EncryptionKeyHolderComponent>(ent);
        }
        if (ent.Comp.AddedRadio)
            RemComp<ActiveRadioComponent>(ent);
        else if (TryComp<ActiveRadioComponent>(ent, out var radio))
        {
            foreach (var channel in ent.Comp.ExtraChannels)
                radio.Channels.Remove(channel);
        }
    }

    private RadioChannelPrototype? StationChannel(Device ent, string part, EncryptionKeyHolderComponent keys)
    {
        var requested = Setting(ent, part, "channel").Text?.Trim();
        if (string.IsNullOrEmpty(requested))
            requested = keys.DefaultChannel ?? "Common";

        foreach (var id in keys.Channels)
        {
            if (_proto.TryIndex(id, out var channel) &&
                (channel.ID.Equals(requested, StringComparison.OrdinalIgnoreCase) ||
                 channel.LocalizedName.Equals(requested, StringComparison.OrdinalIgnoreCase)))
                return channel;
        }
        return null;
    }

    private V ReadStationRadio(Device ent, string part, string field)
    {
        if (!TryComp<EncryptionKeyHolderComponent>(ent, out var keys))
            return V.Zero;
        if (field == "channels")
            return new V(string.Join(",", keys.Channels.OrderBy(c => c.Id)));

        var channel = StationChannel(ent, part, keys);
        return field switch
        {
            "channel" => new V(channel?.ID ?? ""),
            "tts" => Setting(ent, part, "tts"),
            "ready" => Flag(channel != null && Setting(ent, part, "listen").Text != "off"),
            "listen" => Flag(Setting(ent, part, "listen").Text != "off"),
            "volume" => Setting(ent, part, "volume"),
            "signal" => Flag(channel != null && Setting(ent, part, "listen").Text != "off" &&
                Setting(ent, part, "received").AsNumber() > _timing.CurTime.TotalSeconds),
            "sender" => channel == null ? V.Zero : Setting(ent, part, "sender"),
            _ => channel == null ? V.Zero : Setting(ent, part, "message"),
        };
    }

    private void SendStationRadio(Device ent, string part, string text)
    {
        ent.Comp.Settings[part + ".result"] = V.Zero;
        if (ent.Comp.Tripped || string.IsNullOrWhiteSpace(text) || text.Length > 200 ||
            text.Any(char.IsControl) || !TryComp<EncryptionKeyHolderComponent>(ent, out var keys) ||
            StationChannel(ent, part, keys) is not { } channel || !Ready(ent, "$station", 2f))
            return;

        var synth = Setting(ent, part, "tts").Text;
        if (synth != null && Usable(ent, synth, out var proto) && proto.Role == Role.SpeechSynthesizer)
            WithVoice(ent, synth, text, () => _stationRadio.SendRadioMessage(ent.Owner, text, channel, ent.Owner));
        else
            _stationRadio.SendRadioMessage(ent.Owner, text, channel, ent.Owner);
        ent.Comp.Settings[part + ".result"] = V.One;
    }

    private void OnStationMessage(Device ent, ref RadioReceiveEvent args)
    {
        var r = ent.Comp;
        if (args.RadioSource == ent.Owner || args.MessageSource == ent.Owner || r.Tripped ||
            !r.Roles.TryGetValue(Role.StationRadio, out var receivers) ||
            !TryComp<EncryptionKeyHolderComponent>(ent, out var keys) ||
            !Operational(ent, Comp<GizmoCaseComponent>(ent)))
            return;

        var fromGizmo = TryComp<GizmoRuntimeComponent>(args.MessageSource, out var source);
        if (source?.ReplyingToGizmo == true)
            return;

        foreach (var part in receivers)
        {
            if (Setting(ent, part, "listen").Text == "off" || !r.Net.LinkedToProcessor(r.Parts[part]) || StationChannel(ent, part, keys)?.ID != args.Channel.ID ||
                !Usable(ent, part, out _))
                continue;

            var message = new V(args.Message.Length > 200 ? args.Message[..200] : args.Message);
            var sender = Name(args.MessageSource);
            r.Settings[part + ".sender"] = new V(sender);
            r.Settings[part + ".message"] = message;
            r.Settings[part + ".received"] = new V(_timing.CurTime.TotalSeconds + 15);
            var volume = Setting(ent, part, "volume");
            if (volume.AsNumber() > 0)
                Notify(ent, "click", new V(2), volume);
            Enqueue(ent, Ev.Signal, part, "signal", message, sender: sender, fromGizmo: fromGizmo);
        }
    }
}
