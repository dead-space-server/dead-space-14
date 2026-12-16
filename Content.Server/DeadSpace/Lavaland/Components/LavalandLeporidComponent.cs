// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.NPC.Prototypes;
using Content.Shared.Stacks;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Lavaland.Components;

/// <summary>
/// A snow dog. Wild, it keeps to its pack and harms no one until it is hit: then the whole pack fights back. Fed, it
/// comes to trust the one who feeds it, and in the end serves them (see <see cref="LavalandTamedComponent"/>),
/// warming them while they are near.
/// </summary>
[RegisterComponent]
public sealed partial class LavalandLeporidComponent : Component
{
    /// <summary>A pup neither leads the pack while there is an adult, nor fights for it.</summary>
    [DataField]
    public bool Pup;

    /// <summary>Trust gained for food with this tag.</summary>
    [DataField]
    public Dictionary<ProtoId<TagPrototype>, float> FoodTags = new();

    /// <summary>Trust gained for one piece of this stack.</summary>
    [DataField]
    public Dictionary<ProtoId<StackPrototype>, float> FoodStacks = new();

    /// <summary>It serves whoever it trusts this much.</summary>
    [DataField]
    public float MaxTrust = 100f;

    /// <summary>Trust lost per point of damage.</summary>
    [DataField]
    public float TrustPerDamage = 2f;

    [DataField]
    public TimeSpan FeedCooldown = TimeSpan.FromSeconds(4);

    /// <summary>It takes no food from someone who has hit it this recently.</summary>
    [DataField]
    public TimeSpan GrudgeTime = TimeSpan.FromSeconds(25);

    /// <summary>The sides it takes when tamed.</summary>
    [DataField(required: true)]
    public List<ProtoId<NpcFactionPrototype>> TamedFactions = new();

    /// <summary>How near its master must be for it to warm them.</summary>
    [DataField]
    public float WarmRange = 3.5f;

    /// <summary>Degrees per second.</summary>
    [DataField]
    public float WarmRate = 4f;

    /// <summary>It warms no higher than this, K.</summary>
    [DataField]
    public float WarmTemperature = 310f;

    /// <summary>All of its pack, itself too: one list for them all.</summary>
    [ViewVariables]
    public List<EntityUid> Pack = new();

    /// <summary>Who it walks after.</summary>
    [ViewVariables]
    public EntityUid? Leader;

    [ViewVariables]
    public readonly Dictionary<EntityUid, float> Trust = new();

    [ViewVariables]
    public readonly Dictionary<EntityUid, TimeSpan> GrudgeUntil = new();

    public TimeSpan NextFeed;
    public TimeSpan NextUpdate;
}

/// <summary>Lets a leporid pack out around itself soon after it appears, and is gone.</summary>
[RegisterComponent]
public sealed partial class LavalandLeporidPackComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Adult;

    [DataField(required: true)]
    public EntProtoId Pup;

    [DataField]
    public int MinAdults = 2;

    [DataField]
    public int MaxAdults = 3;

    [DataField]
    public int MinPups = 1;

    [DataField]
    public int MaxPups = 2;

    [DataField]
    public int Radius = 2;

    /// <summary>The biome places it before the rocks around it: the pack waits for them.</summary>
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(2);

    public TimeSpan SpawnAt;
}
