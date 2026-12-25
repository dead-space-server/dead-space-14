// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Vampire;

[Prototype]
public sealed partial class VampireClanPrototype : IPrototype
{
    [IdDataField] public string ID { get; private set; } = default!;
    [DataField(required: true)] public VampireClan Clan;
    [DataField(required: true)] public LocId Briefing;
    [DataField(required: true)] public LocId Name;
    [DataField(required: true)] public LocId Difficulty;
    [DataField(required: true)] public LocId Summary;
    [DataField] public Color Accent = Color.DarkRed;
    [DataField] public EntProtoId? Objective;
    [DataField] public int Capacity = 65;
    [DataField] public float FeedMultiplier = 1;
    [DataField] public int Metabolism = 2;
}
