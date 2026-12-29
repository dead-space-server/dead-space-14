// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Client.UserInterface;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.ContentPack;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;
using static Content.Client.DeadSpace.Gizmo.UI.GizmoChrome;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoWorkshop
{
    private GizmoLabWindow? _playWindow;
    private BoxContainer _codeTools = default!;
    private BoxContainer _hudTools = default!;
    private readonly LineEdit _filter = new() { HorizontalExpand = true };
    private readonly OptionButton _pictures = new() { MinWidth = 142 };
    private GizmoSpriteCatalog.Entry[] _results = [];
    private readonly TextureRect _icon = new() { MinSize = new Vector2(32), Stretch = TextureRect.StretchMode.Scale };

    private void BuildEditors()
    {
        var fonts = IoCManager.Resolve<IResourceCache>();
        var font = new VectorFont(fonts.GetResource<FontResource>("/Fonts/RobotoMono/RobotoMono-Bold.ttf"), 11);
        _code.Stylesheet = _markup.Stylesheet = new Stylesheet([
            StylesheetHelpers.Element<TextEdit>().Prop("font", font).Prop("font-color", Text)
        ]);
        var left = Column();
        var right = Column();
        var a = Card(Gold, left);
        var b = Card(Mint, right);
        a.VerticalExpand = b.VerticalExpand = true;
        a.SizeFlagsStretchRatio = 1.05f;
        _editorRow.AddChild(a);
        _editorRow.AddChild(b);
        left.AddChild(_editorTitle);
        _soundTools = Row(left);
        BuildSounds(_soundTools);
        BuildSections(left);
        _codeTools = Row(left);
        _filter.PlaceHolder = L("sprites");
        _codeTools.AddChild(_filter);
        _filter.OnTextChanged += _ => Pictures();
        _codeTools.AddChild(_icon);
        _codeTools.AddChild(_pictures);
        _pictures.OnItemSelected += e =>
        {
            _pictures.SelectId(e.Id);
            Icon();
        };
        Key(_codeTools, "insert", () =>
        {
            if ((uint) _pictures.SelectedId < _results.Length)
                _code.InsertAtCursor(_results[_pictures.SelectedId].Id);
        });
        Key(_codeTools, "crew", () => Send?.Invoke(new GizmoCrewRequest()));
        Pictures();
        _hudTools = Row(left);
        _hudTools.Visible = false;
        Key(_hudTools, "panel", () =>
        {
            if (_markup.TextLength != 0 && !Confirm("replacehud"))
                return;
            Set(_markup, GizmoStudioExamples.Dashboard);
            Edited();
        });
        Key(_hudTools, "label", () => _markup.InsertAtCursor("<text value=\"{score}\"/>"));
        Key(_hudTools, "progress", () => _markup.InsertAtCursor("<progress value=\"{health}\" max=\"100\"/>"));
        Key(_hudTools, "button", () => _markup.InsertAtCursor("<button id=\"add\">+1</button>"));
        left.AddChild(_code);
        left.AddChild(_markup);
        _markup.Visible = false;
        _markup.Placeholder = new Rope.Leaf(L("placeholder"));
        _code.OnTextChanged += _ => Edited();
        _markup.OnTextChanged += _ => Edited();
        left.AddChild(_context);
        var title = Row(right);
        _previewTitle.HorizontalExpand = true;
        title.AddChild(_previewTitle);
        Key(title, "restart", RefreshPreview);
        Key(title, "step", () =>
        {
            var result = _preview.Step(Packed(_stages[_stage]));
            Note(result, result is not ("tick" or "start"));
        });
        right.AddChild(_preview);
        right.AddChild(Caption(L("hint"), Dim));
        _work.AddChild(_levels);
        var footer = Row(_levels);
        Key(footer, "addlevel", () => Modify(0));
        Key(footer, "copy", () => Modify(2));
        Key(footer, "earlier", () => Modify(-1));
        Key(footer, "later", () => Modify(1));
        Key(footer, "cut", () => Modify(3));

    }

    private void Pictures()
    {
        var query = _filter.Text.Trim();
        _results = GizmoSpriteCatalog.All.Where(p => p.Id.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        _pictures.Clear();
        for (var i = 0; i < _results.Length; i++)
            _pictures.AddItem(_results[i].Id, i);
        if (_results.Length > 0)
            _pictures.SelectId(0);
        Icon();
    }

    private void Icon()
    {
        _icon.Texture = null;
        if ((uint) _pictures.SelectedId >= _results.Length)
            return;
        var item = _results[_pictures.SelectedId];
        _icon.Texture = item.Crew >= 0 ? Arcade.GizmoCrewSprites.Icon(item) : _preview.GetFrame(item.Picture);
    }

    internal void Crew(GizmoCrewMenu message)
    {
        if (!_ready || _page != 0 || !_work.Visible || !IsOpen)
            return;
        if (_people is not { IsOpen: true })
        {
            _people = new GizmoCrewWindow();
            _people.Request += m => Send?.Invoke(m);
            _people.Insert += id =>
            {
                if (!_ready || _page != 0 || !_work.Visible)
                    return false;
                _code.InsertAtCursor(id);
                return true;
            };
            _people.OpenCentered();
        }
        _people.Receive(message);
    }

    private static void Set(TextEdit field, string value)
    {
        field.TextRope = new Rope.Leaf(value);
        field.CursorPosition = field.SelectionStart = default;
    }

    private void LoadStage()
    {
        var (body, hud) = GizmoProject.Separate(_stages[_stage]);
        _body = body;
        _lastHud = hud;
        _busy = true;
        Set(_markup, hud);
        _busy = false;
        SelectSection(IsMap(body) && _section != 3 ? 0 : 3);
        _stageList.Clear();
        for (var i = 0; i < _stages.Count; i++)
        {
            var label = GizmoProject.LevelTitle(_stages[i]);
            _stageList.AddItem(label == "" ? L("level") + " " + (i + 1) : $"{i + 1}  /  {label}", i);
        }
        _stageList.SelectId(_stage);
        Meter();
    }

    private void Meter()
    {
        var source = Source;
        Capacity(source);
        _levels.Visible = GizmoArcadeLevel.Editable(_stages[0]) ||
                          GizmoArcadeLevel.Identify(_stages[0]) is GizmoArcadeMap.Hangar or GizmoArcadeMap.Castle;
    }

    private void Edited()
    {
        if (_busy || _stages.Count == 0)
            return;
        _busy = true;
        try
        {
            var code = _code.TextLength > GizmoProject.MaxSource ? null : Rope.Collapse(_code.TextRope).Replace("\r", "");
            var hud = _markup.TextLength > 5000 ? null : Rope.Collapse(_markup.TextRope).Replace("\r", "");
            var body = code == null ? null : code == _lastCode ? _body : ReplaceSection(code);
            var part = body != null && hud != null ? GizmoProject.Combine(body, hud) : "";
            if (body == null || code == null || hud == null ||
                Source.Length - _stages[_stage].Length + part.Length > GizmoProject.MaxSource ||
                part.Split('\n').Any(l => l.Trim() == ":next"))
            {
                if (code != _lastCode)
                    Set(_code, _lastCode);
                if (hud != _lastHud)
                    Set(_markup, _lastHud);
                Note(L("limit"), true);
                return;
            }
            _body = body;
            _lastCode = code;
            _lastHud = hud;
            _stages[_stage] = part;
            _confirm = "";
            _refresh = 0.48f;
            Meter();
        }
        finally
        {
            _busy = false;
        }
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (_refresh <= 0 || !_work.Visible || _page == 2)
            return;
        _refresh -= args.DeltaSeconds;
        if (_refresh <= 0)
            RefreshPreview();
    }

    private void RefreshPreview()
    {
        _refresh = 0;
        UpdateSections();
        var source = _stages[_stage];
        var error = _preview.Play(Packed(source), false);
        _preview.Pause(false);
        _previewTitle.Text = L(error == "" ? "preview" : "fix");
        _previewTitle.FontColorOverride = error == "" ? Mint : Coral;
        if (error != "")
            Note(error, true);
        else if (_status.FontColorOverride == Coral)
            Note(L("updated"));
    }

    private bool SyncMap()
    {
        if (_page != 2)
            return true;
        if (_topCanvas != null)
        {
            var next = _topCanvas.Source;
            if (next == _stages[_stage])
                return true;
            if (Source.Length - _stages[_stage].Length + next.Length > GizmoProject.MaxSource || !GizmoProject.Fits(next))
            {
                Note(L("limit"), true);
                return false;
            }
            _stages[_stage] = next;
            LoadStage();
            return true;
        }
        if (_map == null)
            return true;
        if (_map.Pending)
            return false;
        var changed = _map.CurrentSource;
        if (changed == _mapSeed)
            return true;
        if (Source.Length - _stages[_stage].Length + changed.Length > GizmoProject.MaxSource)
        {
            Note(L("limit"), true);
            return false;
        }
        _stages[_stage] = _mapSeed = changed;
        LoadStage();
        return true;
    }

    private void Page(int index)
    {
        if (!SyncMap())
            return;
        _page = index;
        Highlight(_tabs, index);
        _editorRow.Visible = index != 2;
        _maps.Visible = index == 2;
        _code.Visible = _codeTools.Visible = index == 0;
        _markup.Visible = _hudTools.Visible = index == 1;
        _editorTitle.Text = L(index == 1 ? "layout" : "program");
        _context.Text = L(index == 1 ? "layouthelp" : "codehelp");
        UpdateSections();
        _confirm = "";
        if (index == 2)
            MapPage();
        else
            RefreshPreview();
        Meter();
    }

    private void MapPage()
    {
        var text = _stages[_stage];
        if (_topCanvas != null && _topCanvas.Source == text && GizmoTopPlan.Supports(text))
            return;
        _topCanvas = null;
        if (_map != null && _mapSeed == text)
            return;
        _map = null;
        _maps.RemoveAllChildren();
        if (GizmoTopPlan.Supports(text))
        {
            try
            {
                BuildTopMap(text);
            }
            catch (GizmoScriptException e)
            {
                _maps.AddChild(Header($"L{e.Line}  {e.Message}"));
                Key(_maps, "code", () => Page(0));
            }
            return;
        }
        var expanded = GizmoSectorDraft.Expand(text, IoCManager.Resolve<IResourceManager>());
        if (!GizmoSectorDraft.Supports(expanded) && !GizmoMapDraft.TryRead(expanded, out _))
        {
            _maps.AddChild(Header(L(GizmoArcadeLevel.Editable(expanded) ? "badmap" : "nomap")));
            Key(_maps, "markup", () => Page(1));
            _maps.AddChild(new Control { VerticalExpand = true });
            return;
        }
        try
        {
            _map = new GizmoMapWindow(expanded, true) { HubSend = q => Send?.Invoke(q) };
            _mapSeed = _map.CurrentSource;
            _map.Change = source =>
            {
                Capacity(string.Join(GizmoProject.Separator, _stages.Select((stage, i) => i == _stage ? source : stage)));
                _confirm = "";
            };
            _map.Export = (source, play, x, y, _) =>
            {
                if (!SyncMap())
                    return L("limit");
                if (play)
                    return OpenPlay(source, x, y);
                Page(0);
                return "";
            };
            _maps.AddChild(_map.Body);
        }
        catch (GizmoScriptException e)
        {
            _maps.AddChild(Header($"L{e.Line}  {e.Message}"));
            Key(_maps, "code", () => Page(0));
        }
    }

    private void ChangeLevel(int index)
    {
        if (!SyncMap() || index < 0 || index >= _stages.Count)
            return;
        _stage = index;
        _map = null;
        LoadStage();
        PageAfterChange();
    }

    private void PageAfterChange()
    {
        var page = _page;
        _page = 0;
        Page(page);
    }

    private void Modify(int operation)
    {
        if (!SyncMap())
            return;
        if (operation is 0 or 2)
        {
            var extra = operation == 2 ? _stages[_stage] : GizmoTopPlan.Supports(_stages[_stage])
                ? GizmoStudioExamples.TopBlank : GizmoSectorDraft.Supports(_stages[_stage])
                ? GizmoSectorDraft.Blank : GizmoMapDraft.Blank(19, 11,
                    GizmoMapDraft.TryRead(_stages[_stage], out var draft) ? draft.Theme : "doom");
            if (_stages.Count >= GizmoProject.MaxStages || Source.Length + extra.Length + GizmoProject.Separator.Length > GizmoProject.MaxSource)
            {
                Note(L("limit"), true);
                return;
            }
            _stages.Insert(++_stage, extra);
        }
        else if (operation == 3)
        {
            if (_stages.Count == 1 || !Confirm("cutask"))
                return;
            _stages.RemoveAt(_stage);
            _stage = Math.Min(_stage, _stages.Count - 1);
        }
        else
        {
            var other = _stage + operation;
            if ((uint) other >= _stages.Count)
                return;
            (_stages[other], _stages[_stage]) = (_stages[_stage], _stages[other]);
            _stage = other;
        }
        _map = null;
        LoadStage();
        PageAfterChange();
    }

    private sealed class TestWindow : GizmoLabWindow
    {
        internal TestWindow(string title)
        {
            Title = title;
            SetSize = new Vector2(920, 600);
            MinSize = new Vector2(540, 380);
        }
    }

    private void Help()
    {
        var window = new TestWindow(L("instructions"));
        var scroll = new ScrollContainer { HScrollEnabled = false, VerticalExpand = true };
        var body = Column();
        var source = _stages[_stage];
        foreach (var line in Loc.GetString("gizmo-work-cookbook").Split('\n'))
            body.AddChild(new Label { Text = line });
        foreach (var topic in new[] { source.Contains("theme side") ? "platform" : GizmoSectorDraft.Supports(source) ? "rooms" : "map", "rules", "hud" })
        {
            body.AddChild(Header(topic.ToUpperInvariant()));
            foreach (var line in GizmoPartHelp.Describe(topic, [], IoCManager.Resolve<IPrototypeManager>()))
                body.AddChild(new Label { Text = line });
        }
        scroll.AddChild(body);
        window.Contents.AddChild(scroll);
        _playWindow?.Close();
        _playWindow = window;
        window.OpenCentered();
    }

    private string OpenPlay(string source, int? x = null, int y = 0)
    {
        var window = new TestWindow(L("play"));
        var board = new GizmoGameBoard();
        window.Contents.AddChild(board.WithCampaignControls());
        var error = board.Play(Packed(source), false);
        if (error != "")
            return error;
        if (x != null && !board.TestAt(x.Value, y))
            return Loc.GetString("gizmo-map-error-position");
        _playWindow?.Close();
        _playWindow = window;
        window.OpenCentered();
        board.GrabKeyboardFocus();
        return "";
    }

    private bool Check()
    {
        if (!SyncMap())
            return false;
        var error = GizmoProject.Check(Packed(Source), IoCManager.Resolve<IPrototypeManager>());
        Note(error == "" ? L("checked") + "  " + _stages.Count : error, error != "");
        return error == "";
    }

    private void Run()
    {
        if (Check() && OpenPlay(Source) is { Length: > 0 } error)
            Note(error, true);
    }
}
