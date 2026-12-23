using Content.Shared.DeadSpace.Humanoid; // DS14
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Interaction;
using Content.Shared.UserInterface;
using Robust.Shared.Serialization;

namespace Content.Shared.MagicMirror;

public abstract partial class SharedMagicMirrorSystem : EntitySystem
{
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] protected SharedUserInterfaceSystem UISystem = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MagicMirrorComponent, AfterInteractEvent>(OnMagicMirrorInteract);
        SubscribeLocalEvent<MagicMirrorComponent, BeforeIntrinsicUIOpenEvent>(OnBeforeIntrinsicUIOpen); // DS14-slimeperson-internal-magic-mirror
        SubscribeLocalEvent<MagicMirrorComponent, BeforeActivatableUIOpenEvent>(OnBeforeUIOpen);
        SubscribeLocalEvent<MagicMirrorComponent, ActivatableUIOpenAttemptEvent>(OnAttemptOpenUI);
        SubscribeLocalEvent<MagicMirrorComponent, BoundUserInterfaceCheckRangeEvent>(OnMirrorRangeCheck);
    }

    private void OnMagicMirrorInteract(Entity<MagicMirrorComponent> mirror, ref AfterInteractEvent args)
    {
        if (!args.CanReach || args.Target == null)
            return;

        UpdateInterface(mirror, args.Target.Value, mirror);
        UISystem.TryOpenUi(mirror.Owner, MagicMirrorUiKey.Key, args.User);
    }

    private void OnMirrorRangeCheck(EntityUid uid, MagicMirrorComponent component, ref BoundUserInterfaceCheckRangeEvent args)
    {
        // DS14-slimeperson-internal-magic-mirror-start
        if (component.Internal)
        {
            args.Result = BoundUserInterfaceRangeResult.Pass;
            return;
        }
        // DS14-slimeperson-internal-magic-mirror-end

        if (args.Result == BoundUserInterfaceRangeResult.Fail)
            return;

        if (component.Target == null || !Exists(component.Target))
        {
            component.Target = null;
            args.Result = BoundUserInterfaceRangeResult.Fail;
            return;
        }

        if (!_interaction.InRangeUnobstructed(component.Target.Value, uid))
            args.Result = BoundUserInterfaceRangeResult.Fail;
    }

    private void OnAttemptOpenUI(EntityUid uid, MagicMirrorComponent component, ref ActivatableUIOpenAttemptEvent args)
    {
        var user = component.Target ?? args.User;

        if (!HasComp<HumanoidAppearanceComponent>(user))
            args.Cancel();
    }

    private void OnBeforeUIOpen(Entity<MagicMirrorComponent> ent, ref BeforeActivatableUIOpenEvent args)
    {
        UpdateInterface(ent, args.User, ent);
    }

    // DS14-slimeperson-internal-magic-mirror-start
    private void OnBeforeIntrinsicUIOpen(Entity<MagicMirrorComponent> ent, ref BeforeIntrinsicUIOpenEvent args)
    {
        UpdateInterface(ent, args.User, ent);
    }
    // DS14-slimeperson-internal-magic-mirror-end

    protected void UpdateInterface(EntityUid mirrorUid, EntityUid targetUid, MagicMirrorComponent component)
    {
        if (!TryComp<HumanoidAppearanceComponent>(targetUid, out var humanoid))
            return;

        component.Target ??= targetUid;

        var hair = humanoid.MarkingSet.TryGetCategory(MarkingCategories.Hair, out var hairMarkings)
            ? new List<Marking>(hairMarkings)
            : new();

        var facialHair = humanoid.MarkingSet.TryGetCategory(MarkingCategories.FacialHair, out var facialHairMarkings)
            ? new List<Marking>(facialHairMarkings)
            : new();

        var state = new MagicMirrorUiState(
            humanoid.Species,
            hair,
            humanoid.MarkingSet.PointsLeft(MarkingCategories.Hair) + hair.Count,
            facialHair,
            humanoid.MarkingSet.PointsLeft(MarkingCategories.FacialHair) + facialHair.Count);

        // DS14-start
        state.HairGradientEnabled = humanoid.HairGradientEnabled;
        state.HairGradientColor = humanoid.HairGradientColor;
        state.HairGradientStyle = humanoid.HairGradientStyle;
        state.HairGradientDensity = humanoid.HairGradientDensity;
        state.HairGradientTransition = humanoid.HairGradientTransition;
        state.FacialHairGradientEnabled = humanoid.FacialHairGradientEnabled;
        state.FacialHairGradientColor = humanoid.FacialHairGradientColor;
        state.FacialHairGradientStyle = humanoid.FacialHairGradientStyle;
        state.FacialHairGradientDensity = humanoid.FacialHairGradientDensity;
        state.FacialHairGradientTransition = humanoid.FacialHairGradientTransition;
        // DS14-end

        // TODO: Component states
        component.Target = targetUid;
        UISystem.SetUiState(mirrorUid, MagicMirrorUiKey.Key, state);
        Dirty(mirrorUid, component);
    }
}

[Serializable, NetSerializable]
public enum MagicMirrorUiKey : byte
{
    Key
}

[Serializable, NetSerializable]
public enum MagicMirrorCategory : byte
{
    Hair,
    FacialHair
}

[Serializable, NetSerializable]
public sealed partial class MagicMirrorSelectMessage : BoundUserInterfaceMessage
{
    public MagicMirrorSelectMessage(MagicMirrorCategory category, string marking, int slot)
    {
        Category = category;
        Marking = marking;
        Slot = slot;
    }

    public MagicMirrorCategory Category { get; }
    public string Marking { get; }
    public int Slot { get; }
}

[Serializable, NetSerializable]
public sealed partial class MagicMirrorChangeColorMessage : BoundUserInterfaceMessage
{
    public MagicMirrorChangeColorMessage(MagicMirrorCategory category, List<Color> colors, int slot)
    {
        Category = category;
        Colors = colors;
        Slot = slot;
    }

    public MagicMirrorCategory Category { get; }
    public List<Color> Colors { get; }
    public int Slot { get; }
}

// DS14-start
[Serializable, NetSerializable]
public sealed partial class MagicMirrorChangeGradientMessage : BoundUserInterfaceMessage
{
    public MagicMirrorChangeGradientMessage(MagicMirrorCategory category, bool enabled, Color color, GradientStyle style, float density, float transition)
    {
        Category = category;
        Enabled = enabled;
        Color = color;
        Style = style;
        Density = density;
        Transition = transition;
    }

    public MagicMirrorCategory Category { get; }
    public bool Enabled { get; }
    public Color Color { get; }
    public GradientStyle Style { get; }
    public float Density { get; }
    public float Transition { get; }
}
// DS14-end

[Serializable, NetSerializable]
public sealed partial class MagicMirrorRemoveSlotMessage : BoundUserInterfaceMessage
{
    public MagicMirrorRemoveSlotMessage(MagicMirrorCategory category, int slot)
    {
        Category = category;
        Slot = slot;
    }

    public MagicMirrorCategory Category { get; }
    public int Slot { get; }
}

[Serializable, NetSerializable]
public sealed partial class MagicMirrorSelectSlotMessage : BoundUserInterfaceMessage
{
    public MagicMirrorSelectSlotMessage(MagicMirrorCategory category, int slot)
    {
        Category = category;
        Slot = slot;
    }

    public MagicMirrorCategory Category { get; }
    public int Slot { get; }
}

[Serializable, NetSerializable]
public sealed partial class MagicMirrorAddSlotMessage : BoundUserInterfaceMessage
{
    public MagicMirrorAddSlotMessage(MagicMirrorCategory category)
    {
        Category = category;
    }

    public MagicMirrorCategory Category { get; }
}

[Serializable, NetSerializable]
public sealed partial class MagicMirrorUiState : BoundUserInterfaceState
{
    public MagicMirrorUiState(string species, List<Marking> hair, int hairSlotTotal, List<Marking> facialHair, int facialHairSlotTotal)
    {
        Species = species;
        Hair = hair;
        HairSlotTotal = hairSlotTotal;
        FacialHair = facialHair;
        FacialHairSlotTotal = facialHairSlotTotal;
    }

    public NetEntity Target;

    public string Species;

    public List<Marking> Hair;
    public int HairSlotTotal;

    public List<Marking> FacialHair;
    public int FacialHairSlotTotal;

    // DS14-start
    public bool HairGradientEnabled;
    public Color HairGradientColor = Color.Black;
    public GradientStyle HairGradientStyle = GradientStyle.Classic;
    public float HairGradientDensity = 0.5f;
    public float HairGradientTransition = 0.5f;

    public bool FacialHairGradientEnabled;
    public Color FacialHairGradientColor = Color.Black;
    public GradientStyle FacialHairGradientStyle = GradientStyle.Classic;
    public float FacialHairGradientDensity = 0.5f;
    public float FacialHairGradientTransition = 0.5f;
    // DS14-end
}

[Serializable, NetSerializable]
public sealed partial class MagicMirrorRemoveSlotDoAfterEvent : DoAfterEvent
{
    public override DoAfterEvent Clone() => this;
    public MagicMirrorCategory Category;
    public int Slot;
}

[Serializable, NetSerializable]
public sealed partial class MagicMirrorAddSlotDoAfterEvent : DoAfterEvent
{
    public override DoAfterEvent Clone() => this;
    public MagicMirrorCategory Category;
}

[Serializable, NetSerializable]
public sealed partial class MagicMirrorSelectDoAfterEvent : DoAfterEvent
{
    public MagicMirrorCategory Category;
    public int Slot;
    public string Marking = string.Empty;

    public override DoAfterEvent Clone() => this;
}

[Serializable, NetSerializable]
public sealed partial class MagicMirrorChangeColorDoAfterEvent : DoAfterEvent
{
    public override DoAfterEvent Clone() => this;
    public MagicMirrorCategory Category;
    public int Slot;
    public List<Color> Colors = new List<Color>();
}

// DS14-start
[Serializable, NetSerializable]
public sealed partial class MagicMirrorChangeGradientDoAfterEvent : DoAfterEvent
{
    public override DoAfterEvent Clone() => this;
    public MagicMirrorCategory Category;
    public bool Enabled;
    public Color Color = Color.Black;
    public GradientStyle Style = GradientStyle.Classic;
    public float Density = 0.5f;
    public float Transition = 0.5f;
}
// DS14-end
