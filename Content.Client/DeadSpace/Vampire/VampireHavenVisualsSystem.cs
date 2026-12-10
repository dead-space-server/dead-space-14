// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Vampire;
using Content.Shared.Storage;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;

namespace Content.Client.DeadSpace.Vampire;

[RegisterComponent]
public sealed partial class VampireHavenVisualsComponent : Component;

public sealed partial class VampireHavenVisualsSystem : VisualizerSystem<VampireHavenVisualsComponent>
{
    protected override void OnAppearanceChange(EntityUid uid, VampireHavenVisualsComponent component,
        ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null)
            return;

        var open = AppearanceSystem.TryGetData<bool>(uid, StorageVisuals.Open, out var storageOpen, args.Component) &&
                   storageOpen;
        var disguised = !open &&
                        AppearanceSystem.TryGetData<bool>(uid, VampireHavenVisuals.Disguised, out var disguise, args.Component) &&
                        disguise;
        var shadow = open &&
                     AppearanceSystem.TryGetData<bool>(uid, VampireHavenVisuals.AwakeningShadow, out var awakening, args.Component) &&
                     awakening;

        var sprite = (uid, args.Sprite);
        SpriteSystem.LayerSetRsiState(sprite, "sarcophagusBase", open ? "dark" : "base");
        RSI.StateId lidState = open ? "open" : "closed";
        if (SpriteSystem.LayerMapTryGet(sprite, "sarcophagusLid", out var lid, false) &&
            SpriteSystem.LayerGetRsiState(sprite, lid) != lidState)
        {
            SpriteSystem.LayerSetRsiState(sprite, lid, lidState);
            SpriteSystem.LayerSetAutoAnimated(sprite, lid, open);
        }
        SpriteSystem.LayerSetVisible(sprite, "sarcophagusBase", !disguised);
        SpriteSystem.LayerSetVisible(sprite, "sarcophagusLid", !disguised);
        SpriteSystem.LayerSetVisible(sprite, "awakeningShadow", shadow);
        SpriteSystem.LayerSetVisible(sprite, "crateDisguiseBase", disguised);
        SpriteSystem.LayerSetVisible(sprite, "crateDisguiseLid", disguised);
    }
}
