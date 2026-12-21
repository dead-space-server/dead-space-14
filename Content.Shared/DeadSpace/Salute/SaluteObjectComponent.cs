// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Chat.Prototypes;
using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Salute;

/// <summary>
/// Something worth saluting. Whoever has just examined it can salute it with the salute key.
/// </summary>
[RegisterComponent]
public sealed partial class SaluteObjectComponent : Component
{
    /// <summary>
    /// How long after examining it the salute key still salutes it.
    /// </summary>
    [DataField]
    public TimeSpan Window = TimeSpan.FromSeconds(15);

    /// <summary>
    /// How far away one may stand to salute it.
    /// </summary>
    [DataField]
    public float Range = 6f;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(2);

    [DataField]
    public ProtoId<EmotePrototype> Emote = "Salute";

    [DataField]
    public LocId ExamineHint = "salute-object-examine";
}

[Serializable, NetSerializable]
public sealed partial class SaluteDoAfterEvent : SimpleDoAfterEvent;
