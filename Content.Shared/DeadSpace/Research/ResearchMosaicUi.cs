// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Research.Prototypes;
using Content.Shared.Research.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Research;

[NetSerializable, Serializable]
public enum ResearchMosaicUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class MosaicSubmitMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class MosaicClearMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class MosaicPlaceMessage(Vector2i cell, ProtoId<ResearchFieldPrototype> field) : BoundUserInterfaceMessage
{
    public Vector2i Cell = cell;
    public ProtoId<ResearchFieldPrototype> Field = field;
}

[Serializable, NetSerializable]
public sealed class MosaicRemoveMessage(Vector2i cell) : BoundUserInterfaceMessage
{
    public Vector2i Cell = cell;
}

[Serializable, NetSerializable]
public sealed class MosaicCombineMessage(
    ProtoId<ResearchFieldPrototype> a,
    ProtoId<ResearchFieldPrototype> b,
    int amount) : BoundUserInterfaceMessage
{
    public ProtoId<ResearchFieldPrototype> A = a;
    public ProtoId<ResearchFieldPrototype> B = b;
    public int Amount = amount;
}

[Serializable, NetSerializable]
public sealed class ResearchMosaicBuiState(
    Dictionary<ProtoId<ResearchFieldPrototype>, int> data,
    ProtoId<TechnologyPrototype>? currentTech,
    MosaicBoard? board,
    Dictionary<Vector2i, ProtoId<ResearchFieldPrototype>>? placement,
    bool isFixed,
    string? status,
    bool statusIsError) : BoundUserInterfaceState
{
    public Dictionary<ProtoId<ResearchFieldPrototype>, int> Data = data;

    public ProtoId<TechnologyPrototype>? CurrentTech = currentTech;

    public MosaicBoard? Board = board;

    public Dictionary<Vector2i, ProtoId<ResearchFieldPrototype>>? Placement = placement;

    public bool Fixed = isFixed;

    public string? Status = status;

    public bool StatusIsError = statusIsError;
}
