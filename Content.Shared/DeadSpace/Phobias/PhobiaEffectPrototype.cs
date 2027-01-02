// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.DeadSpace.Phobias;

[Prototype]
public sealed partial class PhobiaEffectPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public float Range = 5f;

    [DataField]
    public float Duration = 4.5f;

    [DataField]
    public float Cooldown = 30f;

    [DataField]
    public SpriteSpecifier.Rsi? Sprite;

    [DataField]
    public SpriteSpecifier.Rsi? SecondarySprite;

    [DataField(required: true)]
    public SoundSpecifier Sound = default!;

    [DataField]
    public SoundSpecifier? SecondarySound;

    [DataField]
    public List<LocId> Phrases = new();
}
