// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.NPC.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.TheCircle.Obelisk;

/// <summary>The Circle's obelisk: takes ore and flesh, gives equipment and smelted ore.</summary>
[RegisterComponent]
public sealed partial class CircleObeliskComponent : Component
{
    [DataField]
    public Dictionary<ProtoId<CircleObeliskResourcePrototype>, int> Stored = new();

    /// <summary>Recipes made here at least once. They open the ones that require them.</summary>
    [DataField]
    public HashSet<ProtoId<CircleObeliskRecipePrototype>> Made = new();

    /// <summary>Every recipe is open from the start, nothing has to be made first.</summary>
    [DataField]
    public bool AllOpen;

    /// <summary>How many times each limited recipe was ordered here, the ones still in the queue included.</summary>
    [DataField]
    public Dictionary<ProtoId<CircleObeliskRecipePrototype>, int> Ordered = new();

    /// <summary>Everyone has a queue of their own, and the queues run side by side.</summary>
    [ViewVariables]
    public List<CircleObeliskJob> Jobs = new();

    /// <summary>How many items one user can have in the queue.</summary>
    [DataField]
    public int MaxQueue = 10;

    /// <summary>How many units of ore are smelted at once.</summary>
    [DataField]
    public int SmeltBatch = 10;

    /// <summary>Only its members can use the obelisk.</summary>
    [DataField]
    public ProtoId<NpcFactionPrototype> Faction = "Necromorfs";

    /// <summary>Limbs and organs with one of these in the prototype's id are not taken.</summary>
    [DataField]
    public List<string> RejectedFlesh = new();

    /// <summary>What the eardrums of a body count as. They are no organ of their own until a surgeon takes them out.</summary>
    [DataField]
    public ProtoId<CircleObeliskResourcePrototype> Eardrums = "Ears";

    /// <summary>Where the items appear, next to the obelisk itself.</summary>
    [DataField]
    public Vector2 DropOffset = new(0, -1);

    [DataField]
    public SoundSpecifier? FeedSound;

    [DataField]
    public SoundSpecifier? FinishSound;
}

/// <summary><see cref="End"/> is not set while the item waits for the user's previous one.</summary>
[Serializable, NetSerializable]
public sealed class CircleObeliskJob(NetEntity user, ProtoId<CircleObeliskRecipePrototype> recipe)
{
    public readonly NetEntity User = user;
    public readonly ProtoId<CircleObeliskRecipePrototype> Recipe = recipe;
    public TimeSpan? End;
}

[Serializable, NetSerializable]
public enum CircleObeliskUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class CircleObeliskState(
    Dictionary<ProtoId<CircleObeliskResourcePrototype>, int> stored,
    HashSet<ProtoId<CircleObeliskRecipePrototype>> made,
    Dictionary<ProtoId<CircleObeliskRecipePrototype>, int> ordered,
    List<CircleObeliskJob> jobs) : BoundUserInterfaceState
{
    public readonly Dictionary<ProtoId<CircleObeliskResourcePrototype>, int> Stored = stored;
    public readonly HashSet<ProtoId<CircleObeliskRecipePrototype>> Made = made;
    public readonly Dictionary<ProtoId<CircleObeliskRecipePrototype>, int> Ordered = ordered;
    public readonly List<CircleObeliskJob> Jobs = jobs;
}

[Serializable, NetSerializable]
public sealed class CircleObeliskCraftMessage(ProtoId<CircleObeliskRecipePrototype> recipe) : BoundUserInterfaceMessage
{
    public readonly ProtoId<CircleObeliskRecipePrototype> Recipe = recipe;
}

[Serializable, NetSerializable]
public sealed class CircleObeliskSmeltMessage(ProtoId<CircleObeliskResourcePrototype> resource) : BoundUserInterfaceMessage
{
    public readonly ProtoId<CircleObeliskResourcePrototype> Resource = resource;
}
