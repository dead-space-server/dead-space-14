// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.DeadSpace.Gizmo.Arcade;
using System.Globalization;
using System.Numerics;
using Content.Client.DeadSpace.PdaArcade;
using Content.Shared.DeadSpace.Gizmo;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Serialization.TypeSerializers.Implementations;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Maths;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed class GizmoCells : Control
{
    private readonly GizmoWidget _widget;
    private readonly Action<string> _send;
    private readonly bool _locked;
    private readonly List<(Color Fill, Texture? Picture)> _tiles = new();
    private string _digits = "";
    private string _fixed = "";
    private int _selected = -1;
    private int Side => Math.Max(1, Math.Min(PixelSize.X / _widget.Columns, PixelSize.Y / _widget.Rows));

    private int GridHeight => _widget.Tiles.Length == 0 ? Math.Min(352, _widget.Rows * 34) : Math.Min(480, _widget.Rows * 72);

    internal void Fit(float height) =>
        MinHeight = Math.Min(GridHeight, Math.Max(128, MathF.Floor(height / _widget.Rows) * _widget.Rows));

    private int Left => (PixelSize.X - Side * _widget.Columns) / 2;

    public GizmoCells(GizmoWidget widget, bool locked, Action<string> send)
    {
        _widget = widget;
        _locked = locked;
        _send = send;
        MouseFilter = MouseFilterMode.Stop;
        HorizontalExpand = true;
        MinHeight = GridHeight;
        foreach (var tile in widget.Tiles)
            _tiles.Add(Tile(tile));
        RectClipContent = true;
    }

    internal static (Color Fill, Texture? Picture) Tile(string tile)
    {
        var fill = tile switch
        {
            "mint" => GizmoChrome.Mint,
            "blue" => Color.LightSkyBlue,
            "gold" => GizmoChrome.Gold,
            "red" => Color.Salmon,
            "white" => Color.White,
            _ => GizmoChrome.Dim,
        };
        if (tile is "mint" or "blue" or "gold" or "red" or "white" or "gray")
            return (fill, null);
        Texture? texture = null;
        if (GizmoSpriteCatalog.Find(tile) is { Crew: >= 0 } crew)
            texture = GizmoCrewSprites.Icon(crew);
        else if (GizmoSpriteCatalog.Find(tile) is { } entry &&
            IoCManager.Resolve<IResourceCache>().TryGetResource<RSIResource>(
                SpriteSpecifierSerializer.TextureRoot / entry.Picture.RsiPath, out var rsi) &&
            rsi.RSI.TryGetState(entry.Picture.RsiState, out var state))
            texture = state.Frame0;
        return (fill, texture);
    }

    public void Update(string digits, string clues, string selected)
    {
        _digits = digits;
        _fixed = clues;
        if (!int.TryParse(selected, out _selected))
            _selected = -1;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (_locked || args.Function != EngineKeyFunctions.UIClick)
            return;
        args.Handle();
        var px = (int) args.RelativePixelPosition.X - Left;
        var py = (int) args.RelativePixelPosition.Y;
        if (px < 0 || py < 0 || px >= Side * _widget.Columns || py >= Side * _widget.Rows)
            return;
        _send((py / Side * _widget.Columns + px / Side).ToString(CultureInfo.InvariantCulture));
    }

    protected override void Draw(DrawingHandleScreen h)
    {
        var side = Side;
        var font = PdaArcadeArt.Font(Math.Clamp(side / 2, 8, 24));
        var columns = _widget.Columns;
        var group = _widget.Group;
        for (var i = 0; i < columns * _widget.Rows; i++)
        {
            var col = i % columns;
            var row = i / columns;
            var x = Left + col * side;
            var y = row * side;
            var known = i < _fixed.Length && char.IsAsciiDigit(_fixed[i]);
            var focus = _selected >= 0 && (_selected % columns == col || _selected / columns == row);
            var bg = _selected == i ? GizmoChrome.Mint :
                focus ? Color.FromHex("#24505D") : group > 0 && (col / group + row / group) % 2 == 0 ?
                    Color.FromHex("#203548") : Color.FromHex("#192838");
            var dx = group > 0 && col % group == 0 ? 3 : 1;
            var dy = group > 0 && row % group == 0 ? 3 : 1;
            h.DrawRect(new UIBox2(x + Math.Min(side, dx), y + Math.Min(side, dy), x + side, y + side), bg);
            if (i >= _digits.Length || !char.IsAsciiDigit(_digits[i]) || side < 10)
                continue;
            if (_tiles.Count != 0)
            {
                var index = _digits[i] - '1';
                if ((uint) index < _tiles.Count)
                {
                    var (fill, picture) = _tiles[index];
                    var rect = new UIBox2(x + 2, y + 2, x + side - 1, y + side - 1);
                    if (picture != null)
                        h.DrawTextureRect(picture, rect);
                    else
                        h.DrawRect(rect, fill);
                }
                continue;
            }
            var text = new string(_digits[i], 1);
            var pos = new Vector2(x + (side - h.GetDimensions(font, text, 1).X) / 2, y + (side - font.GetLineHeight(1)) / 2);
            h.DrawString(font, pos, text, _selected == i ? Color.Black : known ? Color.White : GizmoChrome.Mint);
        }
    }
}
