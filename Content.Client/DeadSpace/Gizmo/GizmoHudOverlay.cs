// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Inventory;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Shared.Enums;

namespace Content.Client.DeadSpace.Gizmo;

public sealed class GizmoHudOverlay : Overlay
{
    private readonly IEntityManager _entities;
    private readonly InventorySystem _inventory;
    private readonly IPlayerManager _players;
    private readonly Font _font;

    public GizmoHudOverlay(IEntityManager entities, IPlayerManager players, IResourceCache cache)
    {
        _entities = entities;
        _inventory = entities.System<InventorySystem>();
        _players = players;
        _font = new VectorFont(cache.GetResource<FontResource>("/EngineFonts/NotoSans/NotoSans-Regular.ttf"), 12);
    }

    public override OverlaySpace Space => OverlaySpace.ScreenSpace;

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (_players.LocalEntity is not { } wearer || !_inventory.TryGetSlotEntity(wearer, "eyes", out var glasses)
            || !_entities.TryGetComponent<GizmoCaseComponent>(glasses, out var panel) || panel.Hud == "")
            return;
        var handle = args.ScreenHandle;
        var color = Color.TryFromHex(panel.HudColor, out var parsed) ? parsed : Color.White;
        var y = 110f;
        foreach (var line in panel.Hud.Split('\n'))
        {
            handle.DrawString(_font, new Vector2(49, y + 1), line, Color.Black);
            handle.DrawString(_font, new Vector2(48, y), line, color);
            y += 22;
        }
    }
}
