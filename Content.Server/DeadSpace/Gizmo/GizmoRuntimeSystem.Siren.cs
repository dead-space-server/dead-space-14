// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo.Components;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    private static readonly SoundPathSpecifier AmbulanceTone = new("/Audio/Effects/Vehicle/ambulancesiren.ogg");
    private static readonly SoundPathSpecifier PoliceTone = new("/Audio/Effects/Vehicle/policesiren.ogg");

    private V Siren(Device dev, V[] args)
    {
        var r = dev.Comp;
        if (!r.Hardware.Contains("Siren") || !TryComp<GizmoCaseComponent>(dev, out var body))
            return V.Zero;
        var mode = args.ElementAtOrDefault(0).ToString();
        if (mode is "off" or "0")
        {
            StopSiren(dev);
            return V.One;
        }
        var defaults = mode == "1";
        if (defaults)
            mode = body.DefaultSirenLights;
        var sound = args.Length > 1 ? args[1].ToString() : defaults ? body.DefaultSirenSound : mode == "amber" ? "silent" : mode;
        var now = _timing.CurTime;
        if (mode is not ("medical" or "security" or "amber") ||
            sound is not ("medical" or "security" or "silent") || r.OutOfPower || r.Suspended || now < r.NextSiren ||
            _container.IsEntityInContainer(dev) || !Ready(dev, "siren", 1f) || !SpendGlobal(ref _signalsRemaining))
            return V.Zero;
        var seconds = args.Length > 2 ? args[2].AsNumber() : 6;
        if (!double.IsFinite(seconds))
            return V.Zero;
        var audible = !Restricted(dev, "audio") && body.VolumeLimit > 0 && sound != "silent";
        if (r.SirenLight == null)
            r.SirenLimit = now + TimeSpan.FromSeconds(10);
        if (now >= r.SirenLimit)
            return V.Zero;
        var until = now + TimeSpan.FromSeconds(Math.Clamp(seconds, 1, 10));
        if (until > r.SirenLimit)
            until = r.SirenLimit;
        if (body.SirenLights == mode && r.SirenSound == (audible ? sound : "silent") && r.SirenLight != null)
        {
            r.SirenEnd = until;
            return V.One;
        }
        StopSiren(dev, false);
        r.SirenLight = SpawnAttachedTo("GizmoSirenBeam", new EntityCoordinates(dev.Owner, default));
        _light.SetColor(r.SirenLight.Value, mode switch
        {
            "amber" => Color.Orange,
            "security" => Color.DodgerBlue,
            _ => Color.Red,
        });
        if (audible && Ready(dev, "siren-audio", 3f) && SpendGlobal(ref _sirenSounds))
        {
            r.SirenVolume = body.VolumeLimit;
            r.SirenAudio = _audio.PlayPvs(sound == "medical" ? AmbulanceTone : PoliceTone, dev,
                AudioParams.Default.WithLoop(true).WithVolume(Volume(body)))?.Entity;
            if (r.SirenAudio != null)
                r.SirenSound = sound;
        }
        r.SirenEnd = until;
        body.SirenLights = mode;
        Dirty(dev.Owner, body);
        return V.One;
    }

    private void CheckSiren(Device dev, GizmoCaseComponent body, TimeSpan now)
    {
        var r = dev.Comp;
        if (r.SirenLight == null || TerminatingOrDeleted(r.SirenLight.Value) || now >= r.SirenEnd ||
            r.Suspended || r.OutOfPower || r.Tripped || !Operational(dev, body) || _container.IsEntityInContainer(dev))
        {
            StopSiren(dev);
            return;
        }
        if (r.SirenAudio != null && (Restricted(dev, "audio") || body.VolumeLimit < r.SirenVolume))
        {
            r.SirenAudio = _audio.Stop(r.SirenAudio);
            r.SirenSound = "silent";
        }
    }

    private void StopSiren(Device dev, bool cooldown = true)
    {
        var r = dev.Comp;
        if (cooldown && r.SirenLight != null)
            r.NextSiren = _timing.CurTime + TimeSpan.FromSeconds(3);
        if (r.SirenAudio != null)
            r.SirenAudio = _audio.Stop(r.SirenAudio);
        if (r.SirenLight is { } light && !TerminatingOrDeleted(light))
            QueueDel(light);
        r.SirenLight = null;
        r.SirenSound = "silent";
        if (!TerminatingOrDeleted(dev) && TryComp<GizmoCaseComponent>(dev, out var body) && body.SirenLights != "")
        {
            body.SirenLights = "";
            Dirty(dev.Owner, body);
        }
    }
}
