// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Barks;

/// <summary>
/// Makes the entity babble in a voice when it talks.
/// </summary>
[RegisterComponent]
public sealed partial class BarkComponent : Component
{
    [DataField]
    public ProtoId<BarkVoicePrototype> Voice = BarkSettings.FallbackVoice;

    [DataField]
    public float Pitch = 1f;

    [DataField]
    public float Speed = 1f;
}
