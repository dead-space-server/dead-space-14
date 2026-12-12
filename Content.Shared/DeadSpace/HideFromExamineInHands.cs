namespace Content.Shared.DeadSpace;

/// <summary>
/// Hides entity to being seen in hands by examine
/// </summary>
[RegisterComponent]
public sealed partial class HideFromExamineInHandsComponent : Component
{
    [DataField]
    public bool Hide = true;
}