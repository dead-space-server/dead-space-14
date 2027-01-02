// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Changeling;

[Serializable, NetSerializable]
public enum ChangelingWormJarVisuals : byte
{
    ContainsWorm,
}

[Serializable, NetSerializable]
public enum ChangelingForm : byte
{
    Envy,
    Greed,
    Wrath,
    Lust,
    Sloth,
    Hunger,
    Pride,
    Honk,
}

[Serializable, NetSerializable]
public enum ChangelingEvolutionUi : byte
{
    Key,
    Quick,
}

[Serializable, NetSerializable]
public enum ChangelingGenomeCommand : byte
{
    Select,
    Implant,
    Morph,
    Revert,
    Pair,
    Face,
    JobIcon,
}

[Serializable, NetSerializable]
public sealed class ChangelingGenomeMessage(
    ChangelingGenomeCommand command, ChangelingForm form = default, string? morph = null) : BoundUserInterfaceMessage
{
    public ChangelingGenomeCommand Command { get; } = command;
    public ChangelingForm Form { get; } = form;
    public string? Morph { get; } = morph;
}

[Serializable, NetSerializable]
public readonly record struct ChangelingGeneEntry(ChangelingForm Form, bool Open, bool Sample, string? Donor);

[Serializable, NetSerializable]
public readonly record struct ChangelingMorphEntry(string Id, string Name, int Cost, TimeSpan ReadyAt = default);

[Serializable, NetSerializable]
public sealed class ChangelingGenomeState(
    ChangelingForm? primary,
    ChangelingGeneEntry[] genes,
    ChangelingMorphEntry[] morphs,
    int progress,
    int biomass,
    int regrowCost,
    bool canRevert,
    int monsterDrain = -1,
    TimeSpan ultimateReady = default,
    ChangelingPair pair = ChangelingPair.None,
    ChangelingFace[]? faces = null,
    string? face = null,
    string? jobIcon = null) : BoundUserInterfaceState
{
    public ChangelingForm? Primary { get; } = primary;
    public ChangelingGeneEntry[] Genes { get; } = genes;
    public ChangelingMorphEntry[] Morphs { get; } = morphs;
    public int Progress { get; } = progress;
    public int Biomass { get; } = biomass;
    public int RegrowCost { get; } = regrowCost;
    public bool CanRevert { get; } = canRevert;
    public TimeSpan UltimateReady { get; } = ultimateReady;
    public ChangelingPair Pair { get; } = pair;
    public ChangelingFace[] Faces { get; } = faces ?? [];
    public string? Face { get; } = face;
    public string? JobIcon { get; } = jobIcon;
    public int MonsterDrain { get; } = monsterDrain;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class ChangelingEvolutionComponent : Component
{
    public EntityUid? GenomeAction;
    public EntityUid? QuickAction;
    public EntityUid? DrainAction;
    public EntityUid? EscapeAction;
    public bool Worm;
    public bool Dragon;
    public readonly HashSet<ChangelingForm> Expressed = [];
    public List<EntityUid> FormActions = new();
    public List<IComponent> FormComponents = new();
}

[Prototype]
public sealed partial class ChangelingFormPrototype : IPrototype
{
    [IdDataField] public string ID { get; private set; } = default!;
    [DataField(required: true)] public ChangelingForm Form;
    [DataField] public EntProtoId[] Actions = [];
    [DataField] public EntProtoId[] Grants = [];
}

public sealed partial class ChangelingGenomeActionEvent : InstantActionEvent;

public sealed partial class ChangelingReturnBodyEvent : InstantActionEvent;
public sealed partial class ChangelingQuickFormActionEvent : InstantActionEvent;
public sealed partial class ChangelingEscapeActionEvent : InstantActionEvent;
public sealed partial class ChangelingDrainGenomeEvent : EntityTargetActionEvent;

[Serializable, NetSerializable]
public sealed partial class ChangelingDrainGenomeDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class ChangelingOccupyDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class ChangelingRecruitDoAfterEvent : SimpleDoAfterEvent;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ChangelingJobMaskComponent : Component
{
    [AutoNetworkedField] public string? Icon;
}

public enum ChangelingPower : byte
{
    RecordFauna,
    LendFace,
    Monster,
    Eat,
    Sniff,
    Bite,
    Occupy,
    Recruit,
    Brood,
    ShadowTrap,
    Carapace,
    Shield,
    Eye,
    Sidestep,
    Spear,
    SpearFan,
    Breach,
    Rush,
    Spit,
    Inhale,
    Jaws,
    Beam,
    ShadowEye,
    ViewEye,
    ShadowWatch,
    ShadowSnare,
    ShadowRealm,
    HonkDecoy,
    HonkWall,
    HonkPie,
    HonkExit,
    MonsterBite,
    MonsterGrasp,
    MonsterSweep,
    InspectLocus,
    SealWounds,
    ShedShell,
    ShieldShove,
    Hamstring,
    Feint,
    FollowThrough,
    Compel,
    DisarmMind,
    HookSpear,
    TendonThread,
    Stomp,
    Shoulder,
    Brace,
    HurlDebris,
    PeelTrap,
    ConfettiBurst,
    MimeDouble,
}

public sealed partial class ChangelingInstantPowerEvent : InstantActionEvent
{
    [DataField(required: true)] public ChangelingPower Power;
}

public sealed partial class ChangelingEntityPowerEvent : EntityTargetActionEvent
{
    [DataField(required: true)] public ChangelingPower Power;
}

public sealed partial class ChangelingWorldPowerEvent : WorldTargetActionEvent
{
    [DataField(required: true)] public ChangelingPower Power;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class ChangelingAbsoluteEyeComponent : Component;

[RegisterComponent]
public sealed partial class ChangelingMorphComponent : Component;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ChangelingEscapeSmokeComponent : Component
{
    [AutoNetworkedField] public EntityUid? Worm;
}

[Serializable, NetSerializable]
public sealed partial class ChangelingGenomeDoAfterEvent : SimpleDoAfterEvent
{
    public readonly ChangelingGenomeCommand Command;
    public readonly ChangelingForm Form;
    public readonly string? Morph;

    public ChangelingGenomeDoAfterEvent(ChangelingGenomeCommand command, ChangelingForm form, string? morph)
    {
        Command = command;
        Form = form;
        Morph = morph;
    }
}

[Serializable, NetSerializable]
public sealed partial class ChangelingEatOrganicDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public sealed partial class ChangelingChargedPowerEvent : SimpleDoAfterEvent
{
    public readonly ChangelingPower Power;
    public readonly NetCoordinates Location;

    public ChangelingChargedPowerEvent(ChangelingPower power, NetCoordinates location)
    {
        Power = power;
        Location = location;
    }
}

public sealed partial class LeaveAbsorbedVoiceEvent : InstantActionEvent;
