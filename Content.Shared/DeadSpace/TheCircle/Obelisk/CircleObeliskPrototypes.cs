// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.Body.Part;
using Content.Shared.Stacks;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.DeadSpace.TheCircle.Obelisk;

/// <summary>Something the Circle's obelisk accepts and pays with: an ore, a limb or an organ.</summary>
[Prototype]
public sealed partial class CircleObeliskResourcePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    /// <summary>The entity shown in the interface.</summary>
    [DataField(required: true)]
    public EntProtoId Icon;

    [DataField]
    public int Order;

    /// <summary>Ore: every unit of this stack counts as one.</summary>
    [DataField]
    public ProtoId<StackPrototype>? Stack;

    /// <summary>What one unit of the ore is smelted into. Nothing, if it cannot be smelted.</summary>
    [DataField]
    public EntProtoId? Smelted;

    /// <summary>How many one limb or organ counts as: lungs and eyes come in pairs.</summary>
    [DataField]
    public int Amount = 1;

    /// <summary>A severed limb of this type.</summary>
    [DataField]
    public BodyPartType? Part;

    /// <summary>An organ, by the name surgery knows it under.</summary>
    [DataField]
    public string? Organ;

    /// <summary>Shown among the flesh and not among the ores.</summary>
    public bool Flesh => Stack == null;
}

public enum CircleObeliskPath : byte
{
    Blood,
    Guns,
    Ammo,
    Shield,
}

/// <summary>An item the obelisk makes, and its place on one of the paths.</summary>
[Prototype]
public sealed partial class CircleObeliskRecipePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public CircleObeliskPath Path;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public EntProtoId Product;

    /// <summary>Shown instead of the product. An implanter without it is shown by the icon of its implant's action.</summary>
    [DataField]
    public SpriteSpecifier? Icon;

    [DataField]
    public int Amount = 1;

    /// <summary>Centre of the node in the interface, whose tree is 540 by 570.</summary>
    [DataField(required: true)]
    public Vector2 Position;

    /// <summary>Has to be made at the same obelisk first.</summary>
    [DataField]
    public ProtoId<CircleObeliskRecipePrototype>? Requires;

    /// <summary>How many times one obelisk makes it. Without a limit, if not set.</summary>
    [DataField]
    public int? Limit;

    [DataField]
    public TimeSpan Time = TimeSpan.FromSeconds(20);

    [DataField(required: true)]
    public Dictionary<ProtoId<CircleObeliskResourcePrototype>, int> Cost = new();
}
