// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Body.Neurology;
using Content.Shared.DeadSpace.TTS;
using Content.Shared.DoAfter;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Psychiatry;

[RegisterComponent]
public sealed partial class PsychogenFilterComponent : Component;

[RegisterComponent, NetworkedComponent]
public sealed partial class NeuroMeshComponent : Component;

[RegisterComponent, NetworkedComponent]
public sealed partial class EncephalographComponent : Component
{
    [DataField]
    public bool Oscilloscope;

    [ViewVariables]
    public EntityUid? ScanTarget;

    public TimeSpan NextPrint;
    public readonly Queue<(TimeSpan Time, EncephalographBoundUserInterfaceState Sample)> Readings = new();
}

[Serializable, NetSerializable]
public sealed class PrintEncephalographMessage(NetEntity target) : BoundUserInterfaceMessage
{
    public readonly NetEntity Target = target;
}

[RegisterComponent]
public sealed partial class EncephalographSubjectComponent : Component
{
    [ViewVariables]
    public HashSet<EntityUid> Scanners = new();

    [ViewVariables]
    public Dictionary<PsychiatryBrainRegion, float> Activity = new();

    [ViewVariables]
    public TimeSpan NextUiPush;

    public TimeSpan MemoryPeakUntil;

    public TimeSpan NextMotion;
    public TimeSpan NextApparition;
    public TimeSpan NextSignal;
    public EntityUid? SignalSource;
    public PositronicSignal? Signal;
    public int NextPulse;
    public int Reactions;

    public int OperatorSpeech;
    public int PatientSpeech;
}

[Serializable, NetSerializable]
public enum EncephalographUiKey : byte
{
    Key,
    Receiver,
}

[Serializable, NetSerializable]
public sealed class EncephalographBoundUserInterfaceState : BoundUserInterfaceState
{
    public const int WindowSeconds = 16;
    public NetEntity Target;
    public Dictionary<PsychiatryBrainRegion, float> Activity;
    public bool Positronic;
    public BrainShape Shape;
    public string Palette = "";
    public float[] Signals = new float[BrainMap.Count];
    public BrainPoint[] Contacts = [];
    public int Pressure;
    public int Heat;
    public int Coverage;
    public bool Mesh;
    public bool Direct;
    public PositronicSignal? Signal;
    public bool CanTransmit;
    public int OperatorSpeech;
    public int PatientSpeech;

    public EncephalographBoundUserInterfaceState(NetEntity target, Dictionary<PsychiatryBrainRegion, float> activity, bool positronic)
    {
        Target = target;
        Activity = activity;
        Positronic = positronic;
    }
}

[RegisterComponent, NetworkedComponent]
public sealed partial class FirmwarePatchComponent : Component
{
    [DataField]
    public float Delay = 6f;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class HardResetProbeComponent : Component
{
    [DataField]
    public float ShockDamage = 16f;

    [DataField]
    public float DoAfterMinSeconds = 40f;

    [DataField]
    public float DoAfterMaxSeconds = 60f;

    public int Progress;

    public int ProgressSteps = 4;

    public float ProgressHit;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class AdminCurePatchComponent : Component
{
    [DataField]
    public float Delay = 3f;
}

[Serializable, NetSerializable]
public sealed partial class AdminCurePatchDoAfterEvent : SimpleDoAfterEvent
{
    public override DoAfterEvent Clone() => new AdminCurePatchDoAfterEvent();
}
[RegisterComponent, NetworkedComponent]
public sealed partial class CascadeSpikeComponent : Component
{
    [DataField]
    public float Delay = 4f;
}

[Serializable, NetSerializable]
public sealed partial class FirmwarePatchDoAfterEvent : SimpleDoAfterEvent
{
    public override DoAfterEvent Clone() => new FirmwarePatchDoAfterEvent();
}

[Serializable, NetSerializable]
public sealed partial class HardResetDoAfterEvent : DoAfterEvent
{
    [DataField]
    public int Step;

    [DataField]
    public int Steps = 4;

    [DataField]
    public float StepSeconds = 10f;

    [DataField]
    public float HitDamage;

    public override DoAfterEvent Clone()
    {
        return new HardResetDoAfterEvent
        {
            Step = Step,
            Steps = Steps,
            StepSeconds = StepSeconds,
            HitDamage = HitDamage,
        };
    }
}

[Serializable, NetSerializable]
public sealed partial class CascadeSpikeDoAfterEvent : SimpleDoAfterEvent
{
    public override DoAfterEvent Clone() => new CascadeSpikeDoAfterEvent();
}

[RegisterComponent, NetworkedComponent]
public sealed partial class InkblotCardComponent : Component
{
    [DataField(required: true)] public string Plate = default!;

    public bool Speaks => Plate is "xi" or "xii" or "xiii" or "xv" or "xvi";

    public string LineKey(byte variant) => $"inkblot-{Plate}-{variant}";
}

[Serializable, NetSerializable]
public sealed class InkblotSpeechRequest(int token) : BoundUserInterfaceMessage
{
    public readonly int Token = token;
}

[Serializable, NetSerializable]
public sealed class InkblotSpeechMessage(int token, byte variant, byte[]? audio) : BoundUserInterfaceMessage
{
    public readonly int Token = token;
    public readonly byte Variant = variant;
    public readonly byte[]? Audio = TtsAudioLimits.Bounded(audio);
}

[Serializable, NetSerializable]
public enum InkblotUiKey : byte
{
    Key,
}
