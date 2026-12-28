// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.UserInterface.Testing;

internal sealed class GizmoWallFixture : Control
{
    private readonly List<(int X, int Y, GizmoWallSurface Screen)> _screens = new();
    private readonly GizmoWallPainter _painter;
    private readonly Texture _wall;
    private readonly int _tile;

    public GizmoWallFixture(int tile)
    {
        _tile = tile;
        MinSize = new Vector2(11 * tile, 6 * tile);
        var resources = IoCManager.Resolve<IResourceCache>();
        var clyde = IoCManager.Resolve<IClyde>();
        _painter = new GizmoWallPainter(resources, IoCManager.Resolve<IPrototypeManager>());
        _wall = resources.GetResource<RSIResource>(new ResPath("/Textures/Structures/Walls/solid.rsi"))
            .RSI["full"].Frame0;
        void Panel(int x, int y, string layout, string value, string detail = "", int percent = 0)
        {
            if (!GizmoLayout.TryParse(layout, out var result, out var line))
                throw new InvalidOperationException(line.ToString());
            var face = GizmoWallFace.Read(result, "", key => key switch
            {
                "data" => value,
                "note" => detail,
                _ => percent.ToString(),
            })!;
            _screens.Add((x, y, new GizmoWallSurface(clyde, face)));
        }

        Panel(1, 1, """
            <screen theme="station" background="blue" tiles="4x2">
              <icon name="arrow"/><heading>ПРИБЫТИЕ / 02</heading>
              <text value="{data}"/><text value="{note}"/>
              <progress value="{level}"/>
            </screen>
            """, "ЦЕНТКОМ", "Стыковка через 02:15", 65);
        Panel(6, 1, """
            <screen theme="medical" tiles="2x2" background="green">
              <icon name="heart"/><heading>МЕД</heading>
              <text color="green" value="{data}"/>
              <text value="{note}"/>
            </screen>
            """, "03", "свободно коек");
        Panel(9, 1, """
            <screen theme="engineering">
              <icon name="power"/><heading>АКБ</heading>
              <text value="{data}"/><meter value="{level}"/>
            </screen>
            """, "78%", "", 78);
        Panel(9, 2, """
            <screen theme="industrial" background="red">
              <icon name="alert"/><heading>ГАЗ</heading>
              <text color="red" value="{data}"/>
            </screen>
            """, "CO2");
        Panel(1, 4, """
            <screen theme="mono" tiles="3x2">
              <icon name="robot"/><heading>ПИТАНИЕ</heading>
              <text value="{data}"/><chart value="{level}"/>
            </screen>
            """, "2,4 МВт", "", 72);
        Panel(5, 4, """
            <screen theme="industrial" tiles="2x1" background="red">
              <icon name="lock"/><heading>ОТСЕК 4</heading>
              <text value="{data}"/>
            </screen>
            """, "ЗАКРЫТ");
        Panel(5, 5, """
            <screen theme="engineering" tiles="2x1" marquee="on">
              <heading>СЛЕДУЮЩИЙ РЕЙС В 14:30</heading>
              <text value="{data}"/>
            </screen>
            """, "ДОК 12");
        var game = GizmoWallFace.Game(new GizmoMatchView(0, 0, 4, 12, false, false,
            [new GizmoFigure(48, 113, "hamster"), new GizmoFigure(87, 38, "apple")], []), 2, 2);
        _screens.Add((8, 4, new GizmoWallSurface(clyde, game)));
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        UIBox2 Tile(int x, int y) => new(x * _tile, y * _tile, (x + 1) * _tile, (y + 1) * _tile);
        for (var y = 0; y < 6; y++)
        for (var x = 0; x < 11; x++)
            handle.DrawTextureRect(_wall, Tile(x, y));
        foreach (var (left, top, screen) in _screens)
        {
            if (screen.Face.Chart && !screen.Ready)
            {
                foreach (var sample in new[] { 11, 24, 21, 33, 54, 74, 84, 76, 80, 77, 65, 37, 45, 54, 43, 42,
                             52, 65, 54, 62, 70, 87, 95, 92, 83, 89, 84, 74, 73, 79, 83, 72 })
                {
                    screen.Face = screen.Face with { Percent = sample };
                    screen.Render(handle, _painter, 0);
                }
            }
            screen.Render(handle, _painter, 0);
            for (var y = 0; y < screen.Face.Height; y++)
            for (var x = 0; x < screen.Face.Width; x++)
                handle.DrawTextureRect(screen.Section(x, y), Tile(left + x, top + y));
        }
    }

    protected override void ExitedTree()
    {
        foreach (var (_, _, screen) in _screens)
            screen.Dispose();
        _screens.Clear();
        base.ExitedTree();
    }
}
