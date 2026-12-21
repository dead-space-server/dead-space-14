using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared.Changeling;

/// <summary>
/// Action event for Devour, someone has initiated a devour on someone, begin to windup.
/// </summary>
//DS-14 start
public sealed partial class ChangelingDevourActionEvent : EntityTargetActionEvent
{
    public bool Shadow;
}

[ByRefEvent]
public record struct ShadowMealCheck(EntityUid Target, bool Allowed = false);
//DS-14 end

/// <summary>
/// A windup has either successfully been completed or has been canceled. If successful start the devouring DoAfter.
/// </summary>
[Serializable, NetSerializable]
//DS-14 start
public sealed partial class ChangelingDevourWindupDoAfterEvent : DoAfterEvent
{
    public bool Living;
    public bool Shadow;
    public override DoAfterEvent Clone() => new ChangelingDevourWindupDoAfterEvent { Living = Living, Shadow = Shadow };
}
//DS-14 end

/// <summary>
/// The Consumption DoAfter has either successfully been completed or was canceled.
/// </summary>
[Serializable, NetSerializable]
//DS-14 start
public sealed partial class ChangelingDevourConsumeDoAfterEvent : DoAfterEvent
{
    public bool Living;
    public bool Shadow;
    public override DoAfterEvent Clone() => new ChangelingDevourConsumeDoAfterEvent { Living = Living, Shadow = Shadow };
}
//DS-14 end
