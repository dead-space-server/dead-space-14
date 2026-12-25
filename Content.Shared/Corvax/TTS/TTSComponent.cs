using Robust.Shared.GameStates;

namespace Content.Shared.Corvax.TTS;

/// <summary>
/// Apply TTS for entity chat say messages
/// </summary>
[RegisterComponent, NetworkedComponent]
// ReSharper disable once InconsistentNaming
public sealed partial class TTSComponent : Component
{
    // DS14-start
    [DataField("voice")]
    public string? VoiceOverride;

    internal Func<TTSComponent, string?>? ResolveVoicePrototypeId;

    /// <summary>
    /// Voice resolved for the current provider. Assigning a value overrides the saved choices.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public string? VoicePrototypeId
    {
        get => ResolveVoicePrototypeId is { } resolve ? resolve(this) : VoiceOverride;
        set => VoiceOverride = value;
    }

    [ViewVariables(VVAccess.ReadWrite)]
    [DataField("voices")]
    public Dictionary<string, string> Voices { get; set; } = new();
    // DS14-end
}
