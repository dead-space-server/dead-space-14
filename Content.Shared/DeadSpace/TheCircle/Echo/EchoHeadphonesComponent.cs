// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.NPC.Prototypes;
using Content.Shared.Whitelist;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.TheCircle.Echo;

/// <summary>Worn, they show the living that move behind walls as silhouettes, the way a bat hears them.</summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class EchoHeadphonesComponent : Component
{
    /// <summary>Who is drawn in which colour. The first group that fits is taken.</summary>
    [DataField]
    public List<EchoGroup> Groups = new();

    /// <summary>The colour of everyone who fits no group.</summary>
    [DataField]
    public Color DefaultColor = Color.White;

    /// <summary>Nobody is heard further than this, in tiles.</summary>
    [DataField]
    public float Range = 12f;

    /// <summary>Up to here the silhouette is whole. Further away it shrinks to a flash.</summary>
    [DataField]
    public float ClearRange = 4f;

    /// <summary>Behind this many walls the silhouette breaks up and moves in jerks.</summary>
    [DataField]
    public int ChoppyWalls = 2;

    /// <summary>Behind more walls nobody is heard.</summary>
    [DataField]
    public int MaxWalls = 3;

    /// <summary>Seconds between the pulses.</summary>
    [DataField]
    public float PulseInterval = 1.6f;

    /// <summary>How long a pulse at the edge of the range lasts, in seconds.</summary>
    [DataField]
    public float FlashTime = 0.05f;

    /// <summary>Seconds between the jerks of a broken silhouette nearby.</summary>
    [DataField]
    public float ChopInterval = 0.7f;

    /// <summary>How long a broken silhouette nearby is seen after each jerk, in seconds.</summary>
    [DataField]
    public float ChopTime = 0.4f;

    /// <summary>A shift shorter than this, in tiles, makes no sound.</summary>
    [DataField]
    public float MinStep = 0.1f;

    /// <summary>How long whoever has stopped is still heard, in seconds.</summary>
    [DataField]
    public float StepMemory = 0.5f;
}

/// <summary>Fits whoever is in one of the factions or passes the whitelist.</summary>
[DataDefinition]
public sealed partial class EchoGroup
{
    [DataField(required: true)]
    public Color Color;

    [DataField]
    public HashSet<ProtoId<NpcFactionPrototype>> Factions = new();

    [DataField]
    public EntityWhitelist? Whitelist;

    /// <summary>Told apart only by a wearer of the same group, so that a looted pair does not give the group away.</summary>
    [DataField]
    public bool OwnOnly;
}

/// <summary>
/// On whoever wears <see cref="EchoHeadphonesComponent"/>. The client does not know the factions of others, so the
/// server sends the colours, and only to the wearer.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class EchoHearingComponent : Component
{
    public override bool SendOnlyToOwner => true;

    [AutoNetworkedField]
    public EntityUid Headphones;

    /// <summary>Those nearby who fit a group. Everyone else has the default colour.</summary>
    [AutoNetworkedField]
    public Dictionary<NetEntity, Color> Colors = new();

    [ViewVariables]
    public TimeSpan NextUpdate;
}
