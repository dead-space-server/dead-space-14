// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Changeling;

[Serializable, NetSerializable]
public enum ChangelingPair : byte
{
    None,
    Siren,
    Bastion,
    Feast,
    Masquerade,
    Pit,
    Brawl,
}

[Serializable, NetSerializable]
public readonly record struct ChangelingFace(string Key, string Name);

public static class ChangelingPairs
{
    public static bool Available(ChangelingPair pair, IReadOnlySet<ChangelingForm> genes) => pair switch
    {
        ChangelingPair.None => true,
        ChangelingPair.Siren => genes.Contains(ChangelingForm.Lust) && genes.Contains(ChangelingForm.Pride),
        ChangelingPair.Bastion => genes.Contains(ChangelingForm.Sloth) && genes.Contains(ChangelingForm.Greed),
        ChangelingPair.Feast => genes.Contains(ChangelingForm.Wrath) && genes.Contains(ChangelingForm.Hunger),
        ChangelingPair.Masquerade => genes.Contains(ChangelingForm.Envy) && genes.Contains(ChangelingForm.Lust),
        ChangelingPair.Pit => genes.Contains(ChangelingForm.Pride) && genes.Contains(ChangelingForm.Hunger),
        ChangelingPair.Brawl => genes.Contains(ChangelingForm.Honk) && genes.Contains(ChangelingForm.Wrath),
        _ => false,
    };
}
