using Content.Shared.DeadSpace.TTS;
using Content.Shared.DeadSpace.Humanoid; // DS14
using Content.Shared.DisplacementMap;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Inventory;
using Robust.Shared.Enums;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;
using Content.Shared.Corvax.TTS;

namespace Content.Shared.Humanoid;

[NetworkedComponent, RegisterComponent, AutoGenerateComponentState(true)]
public sealed partial class HumanoidAppearanceComponent : Component
{
    public MarkingSet ClientOldMarkings = new();

    [DataField, AutoNetworkedField]
    public MarkingSet MarkingSet = new();

    [DataField]
    public Dictionary<HumanoidVisualLayers, HumanoidSpeciesSpriteLayer> BaseLayers = new();

    [DataField, AutoNetworkedField]
    public HashSet<HumanoidVisualLayers> PermanentlyHidden = new();

    // Couldn't these be somewhere else?

    [DataField, AutoNetworkedField]
    public Gender Gender;

    [DataField, AutoNetworkedField]
    public int Age = 18;

    /// <summary>
    ///     Any custom base layers this humanoid might have. See:
    ///     limb transplants (potentially), robotic arms, etc.
    ///     Stored on the server, this is merged in the client into
    ///     all layer settings.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Dictionary<HumanoidVisualLayers, CustomBaseLayerInfo> CustomBaseLayers = new();

    /// <summary>
    ///     Current species. Dictates things like base body sprites,
    ///     base humanoid to spawn, etc.
    /// </summary>
    [DataField(required: true), AutoNetworkedField]
    public ProtoId<SpeciesPrototype> Species { get; set; }

    // Corvax-TTS-Start
    /// <summary>
    ///     Current voice. Used for correct cloning.
    /// </summary>
    [DataField("voice")]
    // DS14-start
    public ProtoId<TTSVoicePrototype> Voice
    {
        get => TtsVoices.GetValueOrDefault(TTSVoices.Silero, SharedHumanoidAppearanceSystem.DefaultVoice);
        set => TtsVoices[TTSVoices.Silero] = value.Id;
    }

    [DataField]
    public Dictionary<string, string> TtsVoices { get; set; } = new();
    // DS14-end
    // Corvax-TTS-End

    /// <summary>
    ///     The initial profile and base layers to apply to this humanoid.
    /// </summary>
    [DataField]
    public ProtoId<HumanoidProfilePrototype>? Initial { get; private set; }

    /// <summary>
    ///     Skin color of this humanoid.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Color SkinColor { get; set; } = Color.FromHex("#C0967F");

    /// <summary>
    ///     A map of the visual layers currently hidden to the equipment
    ///     slots that are currently hiding them. This will affect the base
    ///     sprite on this humanoid layer, and any markings that sit above it.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Dictionary<HumanoidVisualLayers, SlotFlags> HiddenLayers = new();

    [DataField, AutoNetworkedField]
    public Sex Sex = Sex.Male;

    [DataField, AutoNetworkedField]
    public Color EyeColor = Color.Brown;

    // Corvax-ChatColor-Start
    [DataField("speakerColor")]
    public Color SpeakerColor = Color.White;
    // Corvax-ChatColor-End

    /// <summary>
    ///     Hair color of this humanoid. Used to avoid looping through all markings
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public Color? CachedHairColor;

    /// <summary>
    ///     Facial Hair color of this humanoid. Used to avoid looping through all markings
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public Color? CachedFacialHairColor;

    // DS14-start
    [DataField, AutoNetworkedField]
    public bool HairGradientEnabled;

    [DataField, AutoNetworkedField]
    public Color HairGradientColor = Color.Black;

    [DataField, AutoNetworkedField]
    public GradientStyle HairGradientStyle = GradientStyle.Classic;

    [DataField, AutoNetworkedField]
    public float HairGradientDensity = 0.5f;

    [DataField, AutoNetworkedField]
    public float HairGradientTransition = 0.5f;

    [DataField, AutoNetworkedField]
    public bool FacialHairGradientEnabled;

    [DataField, AutoNetworkedField]
    public Color FacialHairGradientColor = Color.Black;

    [DataField, AutoNetworkedField]
    public GradientStyle FacialHairGradientStyle = GradientStyle.Classic;

    [DataField, AutoNetworkedField]
    public float FacialHairGradientDensity = 0.5f;

    [DataField, AutoNetworkedField]
    public float FacialHairGradientTransition = 0.5f;

    [DataField, AutoNetworkedField]
    public bool BodyGradientEnabled;

    [DataField, AutoNetworkedField]
    public Color BodyGradientColor = Color.Black;

    [DataField, AutoNetworkedField]
    public GradientStyle BodyGradientStyle = GradientStyle.Classic;

    [DataField, AutoNetworkedField]
    public float BodyGradientDensity = 0.5f;

    [DataField, AutoNetworkedField]
    public float BodyGradientTransition = 0.5f;
    // DS14-end

    /// <summary>
    ///     Which layers of this humanoid that should be hidden on equipping a corresponding item..
    /// </summary>
    [DataField]
    public HashSet<HumanoidVisualLayers> HideLayersOnEquip = [HumanoidVisualLayers.Hair];

    /// <summary>
    ///     The displacement maps that will be applied to specific layers of the humanoid.
    /// </summary>
    [DataField]
    public Dictionary<HumanoidVisualLayers, DisplacementData> MarkingsDisplacement = new();
}

[DataDefinition]
[Serializable, NetSerializable]
public readonly partial struct CustomBaseLayerInfo
{
    public CustomBaseLayerInfo(string? id, Color? color = null)
    {
        DebugTools.Assert(id == null || IoCManager.Resolve<IPrototypeManager>().HasIndex<HumanoidSpeciesSpriteLayer>(id));
        Id = id;
        Color = color;
    }

    /// <summary>
    ///     ID of this custom base layer. Must be a <see cref="HumanoidSpeciesSpriteLayer"/>.
    /// </summary>
    [DataField]
    public ProtoId<HumanoidSpeciesSpriteLayer>? Id { get; init; }

    /// <summary>
    ///     Color of this custom base layer. Null implies skin colour if the corresponding <see cref="HumanoidSpeciesSpriteLayer"/> is set to match skin.
    /// </summary>
    [DataField]
    public Color? Color { get; init; }
}
