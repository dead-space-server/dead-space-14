// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Research;

[Serializable, NetSerializable]
public sealed partial class ExperimentScanDoAfterEvent : SimpleDoAfterEvent;

[Serializable, NetSerializable]
public enum ReverseEngineeringUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum ReverseEngineeringVisuals : byte
{
    State,
}

[Serializable, NetSerializable]
public enum ReverseEngineeringState : byte
{
    Empty,
    Loaded,
    Processing,
}

/// <param name="item">Что лежит в приёмнике, null если пусто.</param>
/// <param name="canStudy">Конструкция известна стенду и ещё не изучена.</param>
/// <param name="studied">Такой предмет уже изучали.</param>
/// <param name="canDismantle">Предмет можно разобрать на детали.</param>
[Serializable, NetSerializable]
public sealed class ReverseEngineeringBuiState(
    string? item,
    bool canStudy,
    bool studied,
    bool canDismantle,
    bool processing) : BoundUserInterfaceState
{
    public readonly string? Item = item;
    public readonly bool CanStudy = canStudy;
    public readonly bool Studied = studied;
    public readonly bool CanDismantle = canDismantle;
    public readonly bool Processing = processing;
}

/// <param name="dismantle">Разобрать на детали вместо изучения.</param>
[Serializable, NetSerializable]
public sealed class ReverseEngineeringStartMessage(bool dismantle) : BoundUserInterfaceMessage
{
    public readonly bool Dismantle = dismantle;
}
