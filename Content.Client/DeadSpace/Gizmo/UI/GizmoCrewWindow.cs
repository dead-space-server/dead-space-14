// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Client.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed partial class GizmoTerminalWindow
{
    internal event Action<GizmoCrewRequest>? OnCrew;
    private GizmoCrewWindow? _crewWindow;

    internal void CrewResult(GizmoCrewMenu message)
    {
        if (_watching || !IsOpen)
            return;
        if (_crewWindow is not { IsOpen: true })
        {
            _crewWindow = new GizmoCrewWindow();
            _crewWindow.Request += request => OnCrew?.Invoke(request);
            _crewWindow.Insert += key =>
            {
                if (_watching || _editor.Panel || !_editor.Game && !string.IsNullOrWhiteSpace(_editor.Text))
                    return false;
                _editor.Game = true;
                _editor.Insert(key + " ");
                Launch(1);
                PaintTitle();
                return true;
            };
            _crewWindow.OpenCentered();
        }
        _crewWindow.Receive(message);
    }
}

internal sealed class GizmoCrewWindow : GizmoLabWindow
{
    private readonly LineEdit _filter = new() { HorizontalExpand = true };
    private readonly OptionButton _people = new() { HorizontalExpand = true };
    private readonly OptionButton _saved = new() { HorizontalExpand = true };
    private readonly Label _note = new() { FontColorOverride = GizmoChrome.Gold, ClipText = true };
    private readonly TextureRect _icon = new() { MinSize = new Vector2(96), Stretch = TextureRect.StretchMode.Scale };
    private readonly Label _title = new() { FontColorOverride = GizmoChrome.Mint };
    private readonly Label _id = new();
    private GizmoCrewChoice[] _choices = [];
    private int _ticket;
    private string _selection = "";
    public event Action<GizmoCrewRequest>? Request;
    public event Func<string, bool>? Insert;
    private static string L(string key) => Loc.GetString("gizmo-crew-" + key);

    public GizmoCrewWindow()
    {
        Title = L("title");
        SetSize = new Vector2(595, 475);
        MinSize = new Vector2(520, 460);
        var body = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 7 };
        Contents.AddChild(body);
        body.AddChild(GizmoChrome.Header(L("manifest")));
        _filter.PlaceHolder = L("find");
        _filter.OnTextChanged += _ => Populate();
        _people.OnItemSelected += e => _people.SelectId(e.Id);
        var refresh = new GizmoLabButton { Text = L("refresh") };
        refresh.OnPressed += _ => Request?.Invoke(new GizmoCrewRequest());
        body.AddChild(new BoxContainer { Children = { _filter, refresh } });
        var take = new GizmoLabButton { Text = L("take") };
        take.OnPressed += _ =>
        {
            if ((uint) _people.SelectedId < _choices.Length)
                Request?.Invoke(new GizmoCrewRequest(_choices[_people.SelectedId].Record, _ticket));
        };
        body.AddChild(new BoxContainer { Children = { _people, take } });
        body.AddChild(new Label { Text = L("hint"), FontColorOverride = GizmoChrome.Dim });
        body.AddChild(GizmoChrome.Header(L("library")));
        _saved.OnItemSelected += e =>
        {
            _saved.SelectId(e.Id);
            Select(_items[e.Id]);
        };
        body.AddChild(_saved);
        var info = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, Children = { _title, _id } };
        body.AddChild(new BoxContainer { SeparationOverride = 16, Children = { _icon, info } });
        var copy = new GizmoLabButton { Text = L("copy") };
        copy.OnPressed += _ =>
        {
            if (_selection == "")
                return;
            IoCManager.Resolve<IClipboardManager>().SetText(_selection);
            _note.Text = L("copied");
        };
        var insert = new GizmoLabButton(true) { Text = L("insert"), HorizontalExpand = true };
        insert.OnPressed += _ =>
        {
            if (_selection != "" && Insert?.Invoke(_selection) == true)
                Close();
            else
                _note.Text = Loc.GetString("gizmo-sprite-file");
        };
        body.AddChild(new BoxContainer { Children = { copy, insert } });
        body.AddChild(_note);
    }

    private readonly List<string> _items = new();

    private void Populate()
    {
        _people.Clear();
        var first = -1;
        var query = _filter.Text.Trim();
        for (var i = 0; i < _choices.Length; i++)
        {
            var name = _choices[i].Name + " / " + _choices[i].Job;
            if (!name.Contains(query, StringComparison.OrdinalIgnoreCase))
                continue;
            if (first < 0)
                first = i;
            _people.AddItem(name, i);
        }
        if (first >= 0)
            _people.SelectId(first);
        else
            _people.AddItem(L("empty"), _choices.Length);
    }

    private void Select(string item)
    {
        var parts = item.Split(' ', 2);
        if (GizmoSpriteCatalog.Find(parts[0]) is not { Crew: >= 0 } sprite)
            return;
        _selection = sprite.Id;
        _title.Text = parts.Length == 2 ? parts[1] : L(sprite.Id);
        _id.Text = _selection;
        _icon.Texture = GizmoCrewSprites.Icon(sprite);
        _note.Text = "";
    }

    public void Receive(GizmoCrewMenu message)
    {
        if (message.Error != "")
        {
            _note.Text = L(message.Error);
            return;
        }
        if (message.Result != "")
        {
            if (message.Ticket != _ticket || message.Saved.Length != 1)
                return;
            var name = message.Saved[0].Split(' ', 2)[1];
            _saved.AddItem(name, _items.Count);
            _saved.SelectId(_items.Count);
            _items.Add(message.Result + " " + name);
            Select(_items[^1]);
            _note.Text = L("saved");
            return;
        }
        _choices = message.Choices;
        _ticket = message.Ticket;
        Populate();
        _items.Clear();
        _saved.Clear();
        foreach (var sprite in GizmoSpriteCatalog.All.Where(e => e.Crew >= 0))
        {
            _saved.AddItem(L(sprite.Id), _items.Count);
            _items.Add(sprite.Id);
        }
        foreach (var item in message.Saved)
        {
            var fields = item.Split(' ', 2);
            if (fields.Length != 2 || !GizmoSpriteCatalog.Portrait(fields[0]))
                continue;
            _saved.AddItem(fields[1], _items.Count);
            _items.Add(item);
        }
        _saved.SelectId(0);
        Select(_items[0]);
    }
}
