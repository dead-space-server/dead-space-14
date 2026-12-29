// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.DeadSpace.Gizmo.Arcade;
using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed partial class GizmoTerminalWindow
{
    private const int PageSize = 6;
    private readonly LineEdit _filter = new() { HorizontalExpand = true, IsValid = text => text.Length <= 96 };
    private readonly List<PictureRow> _pictures = new();
    private GizmoTermButton _previous = default!;
    private GizmoTermButton _next = default!;
    private Label _picturePage = default!;
    private int _offset;

    private sealed record PictureRow(BoxContainer Row, TextureRect Icon, GizmoTermButton Id, GizmoTermButton Path)
    {
        public GizmoSpriteCatalog.Entry? Item;
    }

    private Control PictureList(Font font)
    {
        var list = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, MinWidth = 248 };
        _filter.PlaceHolder = Loc.GetString("gizmo-sprite-search");
        _filter.OnTextChanged += _ => ShowPictures(0);
        list.AddChild(_filter);
        var nav = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal };
        _previous = Button("<", font, () => ShowPictures(_offset - PageSize));
        _next = Button(">", font, () => ShowPictures(_offset + PageSize));
        _picturePage = Ink("", font);
        nav.AddChild(_previous);
        nav.AddChild(_next);
        nav.AddChild(_picturePage);
        list.AddChild(nav);
        for (var i = 0; i < PageSize; i++)
        {
            var row = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal };
            var icon = new TextureRect { MinSize = new Vector2(32, 32), Stretch = TextureRect.StretchMode.KeepAspectCentered };
            var id = Button("", font);
            var path = Button("#", font);
            var item = new PictureRow(row, icon, id, path);
            id.OnPressed += () => InsertPicture(item, false);
            path.OnPressed += () => InsertPicture(item, true);
            row.AddChild(icon);
            row.AddChild(id);
            row.AddChild(path);
            _pictures.Add(item);
            list.AddChild(row);
        }
        ShowPictures(0);
        return list;
    }

    private void InsertPicture(PictureRow row, bool path)
    {
        if (_watching || row.Item is not { } item || !row.Row.Visible)
            return;
        if (_editor.Panel || !_editor.Game && !string.IsNullOrWhiteSpace(_editor.Text))
        {
            _gameStatus.Text = Loc.GetString("gizmo-sprite-file");
            return;
        }
        _editor.Game = true;
        _editor.Insert(path ? "\"" + item.Reference + "\" " : item.Id + " ");
        Launch(1);
    }

    private void ShowPictures(int offset)
    {
        var query = _filter.Text.Trim();
        _offset = Math.Clamp(offset, 0, GizmoSpriteCatalog.All.Count - 1);
        var shown = 0;
        for (var i = 0; i < _pictures.Count; i++)
        {
            var row = _pictures[i];
            row.Item = GizmoSpriteCatalog.Search(query, _offset + i);
            row.Row.Visible = row.Item != null;
            if (row.Item is not { } item)
                continue;
            row.Icon.Texture = item.Crew >= 0
                ? GizmoCrewSprites.Icon(item)
                : _gameBoard.GetFrame(item.Picture);
            row.Id.Caption(item.Id);
            row.Id.ToolTip = item.Reference;
            row.Path.ToolTip = Loc.GetString("gizmo-sprite-path") + "\n" + item.Reference;
            shown++;
        }
        _previous.Disabled = _offset == 0;
        _next.Disabled = GizmoSpriteCatalog.Search(query, _offset + PageSize) == null;
        _picturePage.Text = shown == 0 ? Loc.GetString("gizmo-sprite-empty") : $"{_offset + 1} .. {_offset + shown}";
    }

    private bool OpenSprites(string line)
    {
        if (line != "sprites" && !line.StartsWith("sprites ", StringComparison.Ordinal))
            return false;
        if (_watching)
            return true;
        var query = line[7..].Trim();
        if (query.Length > 96)
        {
            if (_page == 0)
                Echo(Loc.GetString("gizmo-sprite-empty"));
            else
                _editor.SetErrors([Loc.GetString("gizmo-sprite-empty")]);
            return true;
        }
        _filter.Text = query;
        ShowPictures(0);
        Launch(3);
        _filter.GrabKeyboardFocus();
        return true;
    }

    private bool GeometryHelp(string line)
    {
        if (line != "geo" && !line.StartsWith("geo ", StringComparison.Ordinal))
            return false;
        if (!int.TryParse(line[3..].Trim(), out var id) || id is < 0 or >= 85)
        {
            _editor.SetErrors(["geo 0..84"]);
            return true;
        }
        var level = new GizmoArcadeLevel(GizmoArcadeMap.Hangar, IoCManager.Resolve<IResourceCache>());
        var sector = level.Sectors[id];
        var lines = new List<string> { $"sector {id} {sector.Floor} {sector.Ceiling} {sector.Light}" };
        if (sector.Door >= 0 || id is 59 or 70)
            lines.Add(Loc.GetString("gizmo-map-locked"));
        foreach (var edge in level.Edges.Where(e => e.A == sector || e.B == sector))
            lines.Add($"{edge.Start.X} {edge.Start.Y}  /  {edge.End.X} {edge.End.Y}");
        _editor.ShowHelp(lines);
        return true;
    }
}
