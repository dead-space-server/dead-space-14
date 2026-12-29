// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Localization;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.DeadSpace.Gizmo;

[Prototype]
public sealed partial class GizmoGameSpritePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public LocId Name;

    [DataField(required: true)]
    public SpriteSpecifier Sprite = default!;
}

public static class GizmoGamePictures
{
    public static SpriteSpecifier? Picture(IPrototypeManager prototypes, string id)
    {
        if (GizmoSpriteCatalog.Find(id) is { Crew: < 0 } entry)
            return entry.Picture;
        return prototypes.TryIndex<GizmoGameSpritePrototype>(id, out var sprite) ? sprite.Sprite : null;
    }

    public static HashSet<string> Collect(IPrototypeManager prototypes)
    {
        var ids = new HashSet<string>();
        foreach (var item in GizmoSpriteCatalog.All)
            ids.Add(item.Id);
        foreach (var sprite in prototypes.EnumeratePrototypes<GizmoGameSpritePrototype>())
        {
            if (sprite.ID.Length == 0 || sprite.ID.Length > 32)
                continue;
            ids.Add(sprite.ID);
        }

        return ids;
    }
}
