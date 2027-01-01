// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Shared.ContentPack;
using Robust.Shared.Prototypes;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed partial class GizmoTerminalWindow
{
    private GizmoMapWindow? _studio;
    private string _studioBuffer = "";
    private int _studioIndex;
    private string? _replaceAsked;
    private void EditHud(string[] args)
    {
        if (!_editor.Game || _editor.Panel)
        {
            _editor.SetErrors([Loc.GetString("gizmo-studio-hudhint")]);
            return;
        }
        var stages = _editor.Text.Split("\n:next\n", StringSplitOptions.None);
        var index = 1;
        if (args.Length > 2 || args.Length == 2 && !int.TryParse(args[1], out index) ||
            index < 1 || index > stages.Length || index > 16)
        {
            _editor.SetErrors([":hud 1..4"]);
            return;
        }
        var stage = stages[index - 1];
        var at = Array.FindIndex(stage.Split('\n'), line => line.Trim() == ":hud");
        if (at < 0)
        {
            var panel = GizmoArcadeLevel.Editable(stage) || GizmoArcadeLevel.Identify(stage) != GizmoArcadeMap.None
                ? GizmoStudioExamples.Dashboard
                : "<screen dock=\"top\">\n  <readout value=\"{score}\"/>\n</screen>";
            var prefix = stage.TrimEnd();
            if (prefix != "")
                prefix += "\n";
            at = prefix.Count(c => c == '\n');
            stages[index - 1] = prefix + ":hud\n" + panel;
            var text = string.Join("\n:next\n", stages);
            if (!GizmoProject.Fits(text) || !_editor.SetText(text, true))
            {
                _editor.SetErrors([Loc.GetString("gizmo-studio-limit")]);
                return;
            }
        }
        _previewSource = null;
        _editor.GoTo(stages.Take(index - 1).Sum(s => s.Count(c => c == '\n') + 2) + at + 2);
    }

    internal void CloseStudio()
    {
        _crewWindow?.Close();
        _crewWindow = null;
        _studio?.Close();
        _studio = null;
        _studioBuffer = "";
    }

    private bool StudioCommand(string line)
    {
        var args = line.TrimStart(':').Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (args.Length == 0 || args[0] is not ("mapedit" or "inspect" or "sounds" or "hud" or "sudoku" or "sudoku!" or "snake" or "snake!" or "crew") && !(args[0] == "run" && args.Length == 3))
            return false;
        if (_watching)
            return true;
        void Hint(string text)
        {
            if (_page == 0)
                Echo(text);
            else
                _editor.SetErrors([text]);
        }

        if (args[0] == "crew")
        {
            OnCrew?.Invoke(new GizmoCrewRequest());
            return true;
        }
        if (args[0] == "hud")
        {
            Launch(1);
            EditHud(args);
            return true;
        }
        if (args[0] is "sudoku" or "sudoku!" or "snake" or "snake!")
        {
            if (_editor.Panel || !args[0].EndsWith('!') && !string.IsNullOrWhiteSpace(_editor.Text))
            {
                Hint(Loc.GetString(_editor.Panel ? "gizmo-map-busy" : "gizmo-studio-sudoku"));
                return true;
            }
            CloseStudio();
            _editor.Game = true;
            _editor.File = "";
            _editor.SetText(args[0].StartsWith("snake", StringComparison.Ordinal) ? GizmoStudioExamples.Snake : GizmoStudioExamples.Sudoku);
            Launch(1);
            PaintTitle();
            return true;
        }
        if (args[0] is "inspect" or "sounds")
        {
            Launch(1);
            if (args[0] == "inspect")
            {
                _gameBoard.Pause(true);
                _editor.ShowHelp(_gameBoard.InspectScenario().Split('\n').ToList());
            }
            else
                _editor.ShowHelp(GizmoPartHelp.Describe("sounds", _parts, IoCManager.Resolve<IPrototypeManager>()));
            return true;
        }
        if (args[0] == "run")
        {
            if (!int.TryParse(args[1], out var x) || !int.TryParse(args[2], out var y) || !_editor.Game)
                Hint(":run X Y");
            else if (TestMap(_editor.Text, x, y) is { Length: > 0 } error)
                Hint(error);
            return true;
        }

        var source = _editor.Text;
        var stages = source.Split("\n:next\n", StringSplitOptions.None);
        var index = 1;
        if (args.Length > 2 || args.Length == 2 && !int.TryParse(args[1], out index) ||
            index < 1 || index > stages.Length || index > 16)
        {
            Hint(":mapedit 1..4");
            return true;
        }
        if (_studio != null && _studioBuffer == source && _studioIndex == index)
        {
            if (!_studio.IsOpen)
                _studio.OpenCentered();
            return true;
        }

        var resources = IoCManager.Resolve<IResourceManager>();
        var seed = GizmoSectorDraft.Expand(stages[index - 1], resources);
        if (GizmoSectorDraft.Supports(seed))
        {
            try
            {
                _ = new GizmoSectorDraft(seed, resources);
            }
            catch (GizmoScriptException e)
            {
                Hint($"L{e.Line}  {e.Message}");
                return true;
            }
        }
        else if (!string.IsNullOrWhiteSpace(seed) && !GizmoMapDraft.TryRead(seed, out _))
        {
            Hint(Loc.GetString("gizmo-studio-single"));
            return true;
        }
        CloseStudio();
        _studioBuffer = source;
        _studioIndex = index;
        _replaceAsked = null;
        _studio = new GizmoMapWindow(seed) { HubSend = q => OnHub?.Invoke(q) };
        _studio.Export = (text, play, x, y, project) =>
        {
            if (_watching)
                return Loc.GetString("gizmo-map-busy");
            if (play)
                return TestMap(text, x, y);
            if (_editor.Panel || _editor.Text != _studioBuffer)
                return Loc.GetString("gizmo-map-busy");
            if (project)
            {
                var bundle = text.Split("\n:next\n", StringSplitOptions.None);
                var ownEdit = bundle.Length == stages.Length && bundle[index - 1].Trim() == _studio.CurrentSource.Trim() &&
                    bundle.Where((_, i) => i != index - 1).SequenceEqual(stages.Where((_, i) => i != index - 1));
                if (!ownEdit && _studioBuffer != "" && text != _studioBuffer && _replaceAsked != text)
                {
                    _replaceAsked = text;
                    return Loc.GetString("gizmo-studio-replace");
                }
            }
            else
            {
                stages[index - 1] = text;
                text = string.Join("\n:next\n", stages);
            }
            if (!GizmoProject.Fits(text) || !_editor.SetText(text, true))
                return Loc.GetString("gizmo-studio-limit");
            _editor.File = "";
            _previewSource = null;
            _studioBuffer = text;
            if (project)
                _studioIndex = 0;
            PaintTitle();
            Launch(1);
            return "";
        };
        _studio.OpenCentered();
        return true;
    }

    private string TestMap(string text, int? x, int y)
    {
        var error = _gameBoard.Play(Packed(text, true));
        if (error.Length > 0)
            return error;
        if (x.HasValue && !_gameBoard.TestAt(x.Value, y))
            return Loc.GetString("gizmo-map-error-position");
        _previewSource = text;
        _gameBoard.Pause(false);
        _gameStatus.Text = Loc.GetString("gizmo-arcade-focus");
        Launch(3);
        _gameBoard.GrabKeyboardFocus();
        return "";
    }
}
