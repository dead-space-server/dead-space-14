// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Vampire;

[Serializable, NetSerializable]
public enum VampireCodexKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class VampireCodexState(
    ProtoId<VampireClanPrototype>? clan,
    float blood,
    int capacity,
    int insight,
    List<ProtoId<VampireLessonPrototype>> learned,
    bool fledgling,
    int bound = 0,
    List<VampireClan>? claimedClans = null,
    bool honk = false,
    int clanThralls = 0,
    int clanFollowers = 0,
    int personalThralls = 0,
    bool hasCoffin = true) : BoundUserInterfaceState
{
    public readonly ProtoId<VampireClanPrototype>? Clan = clan;
    public readonly float Blood = blood;
    public readonly int Capacity = capacity;
    public readonly int Insight = insight;
    public readonly List<ProtoId<VampireLessonPrototype>> Learned = learned;
    public readonly bool Fledgling = fledgling;
    public readonly int Bound = bound;
    public readonly bool Honk = honk;
    public readonly int ClanThralls = clanThralls;
    public readonly int ClanFollowers = clanFollowers;
    public readonly int PersonalThralls = personalThralls;
    public readonly bool HasCoffin = hasCoffin;
    public readonly List<VampireClan> ClaimedClans = claimedClans ?? [];
}

[Serializable, NetSerializable]
public sealed class VampireChooseClanMessage(ProtoId<VampireClanPrototype> clan) : BoundUserInterfaceMessage
{
    public readonly ProtoId<VampireClanPrototype> Clan = clan;
}

[Serializable, NetSerializable]
public sealed class VampireLearnMessage(ProtoId<VampireLessonPrototype> lesson) : BoundUserInterfaceMessage
{
    public readonly ProtoId<VampireLessonPrototype> Lesson = lesson;
}

[Prototype]
public sealed partial class VampireLessonPrototype : IPrototype
{
    [IdDataField] public string ID { get; private set; } = default!;
    [DataField] public VampireClan? Clan;
    [DataField] public EntProtoId? Action;
    [DataField] public LocId? Name;
    [DataField] public LocId? Description;
    [DataField] public bool Passive;
    [DataField] public bool Upgrade;
    [DataField] public bool RequiresCoffin;
    [DataField(required: true)] public int Price;
    [DataField] public bool ElderOnly;
    [DataField] public bool Primordial;
    [DataField] public int RequiredClanThralls;
    [DataField] public int RequiredClanFollowers;
    [DataField] public int RequiredPersonalThralls;
    [DataField(required: true)] public VampireBranch Branch;
    [DataField] public ProtoId<VampireLessonPrototype>? Requires;
}

public enum VampireBranch : byte
{
    Vitality,
    Dominion,
    Omens,
    Obfuscation,
    Terror,
    Potence,
    Celerity,
    Thaumaturgy,
    Wards,
    Honk,
}
