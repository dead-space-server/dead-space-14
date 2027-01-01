// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.ContentPack;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoMapWindow
{
    private static IResourceManager Resources => IoCManager.Resolve<IResourceManager>();
    internal string CurrentSource => _sectors.Visible ? _sectors.Draft.Source : Map.Source;
    private static readonly string[] Rooms = ["normal", "door", "secret", "acid"];
    private static readonly string[] Materials = GizmoArcadeLevel.WallMaterials.ToArray();
    private static readonly string[] Things =
    [
        "start", "guard", "imp", "medkit", "armor", "shotgun", "shells", "ammo", "barrel", "lamp", "decor",
        "clip", "stim", "rocket", "chaingun", "column", "candle", "bluearmor", "healthbonus", "armorbonus",
        "shellbox", "corpse", "gibs", "blood", "deadguard",
    ];
    private readonly GizmoSectorCanvas _sectors = new();
    private Control _tileBar = default!;
    private Control _tiles = default!;
    private Control _sectorBar = default!;
    private Control _plans = default!;
    private readonly BoxContainer _regularObjects = Column();
    private readonly BoxContainer _sectorObjects = Column();
    private readonly BoxContainer _texture = Column();
    private readonly List<Button> _creation = new();
    private readonly OptionButton _roomKind = Choice(Rooms.Select(L).ToArray());
    private readonly OptionButton _material = Choice(Materials);
    private readonly OptionButton _thing = Choice(Things);
    private readonly LineEdit _extra = Input("0");
    private readonly LineEdit _floor = Input("0");
    private readonly LineEdit _ceiling = Input("128");
    private readonly LineEdit _light = Input("205");
    private readonly Label _selected = new() { FontColorOverride = Mint };
    private Button _apply = default!;
    private Button _discard = default!;
    private Button _validate = default!;
    private Button _from = default!;

    private void BuildSectorBar(Control parent)
    {
        var row = Row(parent);
        _sectorBar = row;
        foreach (var name in new[] { "select", "vertex", "room", "close", "exit", "objects", "pan" })
        {
            var command = Command(row, L(name), () => SectorTool(name));
            _toolButtons.Add((name, command));
            if (name is "room" or "close" or "exit")
                _creation.Add(command);
        }
        Command(row, "ABC", () => _sectors.Labels = !_sectors.Labels);
        Command(row, "-", () => _sectors.Zoom(-1));
        Command(row, "1:1", () => _sectors.Zoom(0));
        Command(row, "+", () => _sectors.Zoom(1));
        Command(row, L("undo"), () => Undo(_undo, _redo));
        Command(row, L("redo"), () => Undo(_redo, _undo));
        _sectors.Point = p => _hover.Text = $"  X {p.X}   Y {p.Y}";
        _sectors.Edit = EditSectors;
        _sectors.Test = p => SendToGame(CurrentSource, true, (int) p.X, (int) p.Y);
        _sectors.Select = SelectSector;
        _sectors.Place = PlaceThing;
        _sectors.Error = key => Note(L(key), true);
        _sectors.CloseShape = CloseShape;
    }

    private void BuildSectorPanel(Control parent)
    {
        var side = Side(parent, 172);
        _plans = side.Parent!;
        int[] steps = [1, 4, 8, 16, 32, 64];
        var snap = Choice(steps.Select(v => v.ToString()).ToArray());
        snap.SelectId(3);
        snap.OnItemSelected += e => _sectors.Snap = steps[e.Id];
        void Field(string name, Control input)
        {
            var row = Row(side);
            row.AddChild(new Label { Text = L(name), MinWidth = 72 });
            row.AddChild(input);
        }
        Field("snap", snap);
        side.AddChild(_selected);
        side.AddChild(_texture);
        _texture.AddChild(_roomKind);
        _texture.AddChild(_material);
        _roomKind.OnItemSelected += e => _material.SelectId(e.Id switch { 1 => 3, 3 => 4, _ => 0 });
        Field("floor", _floor);
        Field("ceiling", _ceiling);
        Field("light", _light);
        _apply = Command(side, L("apply"), () =>
        {
            if (Attributes() is { } attributes)
                EditSectors(_sectors.Draft.Apply(_sectors.Selected, attributes));
        });
        _discard = Command(side, "", () =>
        {
            if (Confirm(L("select") + " " + _sectors.Selected))
                EditSectors(_sectors.Draft.Delete(_sectors.Selected));
        });
        if (!_inline)
        {
            PlanButtons(side);
            Command(side, L("grid"), () => SwitchPlan("grid"));
        }
    }

    private void BuildSectorObjects(Control parent)
    {
        parent.AddChild(_sectorObjects);
        var row = Row(_sectorObjects);
        row.AddChild(_thing);
        _extra.ToolTip = L("extra");
        _extra.MinWidth = 68;
        row.AddChild(_extra);
        _thing.OnItemSelected += e =>
        {
            var kind = Things[e.Id];
            _extra.Editable = kind is "start" or "guard" or "imp" or "decor";
            _extra.Text = kind switch { "start" => "0", "decor" => "medibot", "guard" => "30", "imp" => "60", _ => "" };
            SectorTool("objects");
        };
        Command(_sectorObjects, L("place"), () => SectorTool("objects"));
    }

    private void PlanButtons(Control side)
    {
        Command(side, L("platforms"), () => SwitchPlan("platforms"));
        Section(side, "plans");
        foreach (var name in new[] { "blank", "example", "base" })
            Command(side, L(name), () => SwitchPlan(name));
    }

    private void SwitchPlan(string name)
    {
        if ((CurrentSource != _clean || _sectors.Shape.Count != 0) && !Confirm(L(name)))
            return;
        var previous = CurrentSource;
        var template = name switch
        {
            "platforms" => GizmoStudioExamples.Platforms,
            "base" => GizmoArcadeLevel.Template(GizmoArcadeMap.Hangar, Resources),
            "example" => GizmoArcadeLevel.RoomExample,
            "grid" => GizmoMapDraft.Blank(19, 11, "doom"),
            _ => GizmoSectorDraft.Blank,
        };
        if (!LoadDraft(template))
            return;
        Remember(previous);
        if (name == "blank")
        {
            _roomKind.SelectId(0);
            _material.SelectId(0);
            _floor.Text = "0";
            _ceiling.Text = "128";
            _light.Text = "205";
        }
        if (name is "grid" or "platforms")
        {
            _grid.Zoom(0);
            Brush('#');
        }
    }

    private void SetSectors(bool enabled)
    {
        _sectors.Visible = _sectorBar.Visible = _plans.Visible = _sectorObjects.Visible = enabled;
        _grid.Visible = _tileBar.Visible = _tiles.Visible = _regularObjects.Visible = !enabled;
        _validate.Text = L(enabled ? "verify" : "validate");
        _from.Text = L(enabled ? "at" : "from");
        _hover.Text = "";
        _filters.Visible = !enabled;
        if (!enabled)
        {
            _sectors.Cancel();
            Tool("pen");
            return;
        }
        _texture.Visible = !_sectors.Draft.Hangar;
        foreach (var button in _creation)
            button.Visible = _texture.Visible;
        _discard.Text = L(_texture.Visible ? "drop" : "restore");
    }

    private bool LoadSectors(string source, bool fit)
    {
        try
        {
            var draft = new GizmoSectorDraft(source, Resources);
            var reset = fit || !_sectors.Visible || _sectors.Draft.Hangar != draft.Hangar;
            _sectors.Load(draft, reset);
            SetSectors(true);
            SelectSector(reset ? draft.Level?.Locate(draft.Things.FirstOrDefault(t => t.Kind == "start")?.Point ??
                Vector2.Zero)?.Id ?? -1 : _sectors.Selected);
            if (reset)
                SectorTool(draft.Level == null ? "room" : "select");
            Changed();
            return true;
        }
        catch (GizmoScriptException e)
        {
            Note($"L{e.Line}  {e.Message}", true);
            return false;
        }
    }

    private void EditSectors(string candidate)
    {
        var previous = CurrentSource;
        if (previous != candidate && LoadSectors(candidate, false))
        {
            Remember(previous);
            Note(L("tool-" + _sectors.Tool));
        }
    }

    private void SelectSector(int index)
    {
        var draft = _sectors.Draft;
        if (draft.Level == null || (uint) index >= draft.Level.Sectors.Length)
            index = -1;
        _sectors.Selected = index;
        _selected.Text = index < 0 ? L("newroom") : L("select") + "  " + index;
        _apply.Disabled = _discard.Disabled = index < 0;
        if (index < 0)
            return;
        var sector = draft.Level!.Sectors[index];
        _floor.Text = ((int) sector.Floor).ToString();
        _ceiling.Text = ((int) sector.Ceiling).ToString();
        _light.Text = sector.Light.ToString();
        if (draft.Hangar)
        {
            _apply.Disabled = _discard.Disabled = sector.Door >= 0 || index is 59 or 70;
            if (_apply.Disabled)
                _selected.Text += "  [*]";
            return;
        }
        var values = draft.Attributes(index).Split(' ');
        _roomKind.SelectId(Array.IndexOf(Rooms, values[0]));
        _material.SelectId(Array.IndexOf(Materials, values[4]));
        _ceiling.Text = values[2];
    }

    private string? Attributes()
    {
        if (!int.TryParse(_floor.Text, out var low) || !int.TryParse(_ceiling.Text, out var high) ||
            !int.TryParse(_light.Text, out var light) || light is < 0 or > 255 || low is < -256 or > 256 ||
            high is < -200 or > 512 || high - low < 56)
        {
            Note(L("values"), true);
            return null;
        }
        return $"{Rooms[_roomKind.SelectedId]} {low} {high} {light} {Materials[_material.SelectedId]}";
    }

    private void SectorTool(string name)
    {
        if (name == "close")
        {
            CloseShape();
            return;
        }
        if (_sectors.Shape.Count != 0 && name != "room" && !Confirm(L(name)))
            return;
        if (name != _sectors.Tool)
            _sectors.Cancel();
        ShowTool(name);
        _sectors.Tool = name;
        if (name == "room")
        {
            if (_sectors.Selected >= 0 && _roomKind.SelectedId != 0)
            {
                _roomKind.SelectId(0);
                _material.SelectId(0);
            }
            SelectSector(-1);
        }
        _tool.Text = L(name) + (name == "objects" ? "  " + Things[_thing.SelectedId] : "");
        _tool.FontColorOverride = Mint;
        Note(L("tool-" + name));
    }

    private bool OpenContour()
    {
        if (!_sectors.Visible || _sectors.Shape.Count == 0)
            return false;
        Note(L("unfinished"), true);
        return true;
    }

    private void CloseShape()
    {
        if (_sectors.Shape.Count < 3)
        {
            Note(L("vertices"), true);
            return;
        }
        if (Attributes() is not { } attributes)
            return;
        var candidate = _sectors.Draft.AddRoom(attributes, _sectors.Shape);
        EditSectors(candidate);
        if (CurrentSource == candidate)
        {
            SelectSector(_sectors.Draft.Level!.Sectors.Length - 1);
            SectorTool("select");
        }
    }

    private void PlaceThing(Vector2 point)
    {
        var kind = Things[_thing.SelectedId];
        var extra = _extra.Text.Trim();
        if (_sectors.Draft.Level?.Locate(point) is not { Door: < 0 })
        {
            Note(Loc.GetString("gizmo-map-error-position"), true);
            return;
        }
        var valid = kind switch
        {
            "decor" => extra.Length <= 48 && GizmoSpriteCatalog.Find(extra) != null,
            "start" => int.TryParse(extra, out var angle) && angle is >= -360 and <= 360,
            "guard" or "imp" => int.TryParse(extra, out var hp) && hp is >= 1 and <= 500,
            _ => extra == "",
        };
        if (!valid)
        {
            Note(L("extra"), true);
            return;
        }
        EditSectors(_sectors.Draft.Place(kind, point, extra));
    }
}
