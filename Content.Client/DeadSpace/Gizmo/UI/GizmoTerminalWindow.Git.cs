// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Content.Shared.DeadSpace.Gizmo.Script;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed partial class GizmoTerminalWindow
{
    private static int _gitSerial;
    private GizmoHubCard? _remote;
    private GizmoHubRequest? _gitPending;
    private readonly List<GizmoNugget> _packages = [];
    private float _pushDelay;
    private Dictionary<string, string> _imports = new();
    private readonly List<GizmoHubChange> _stage = new();
    private string _pullDraft = "";
    private string _pullMode = "";

    private static string GitText(string key) => Loc.GetString("gizmo-hub-" + key);
    private string DraftKind => _editor.Panel ? "ui" : _editor.Game ? "game" : "code";
    private string Packed(string text, bool game) => GizmoLibrary.Pack(text, _packages, game);

    private void ForgetGit()
    {
        _remote = null;
        _stage.Clear();
        _gitPending = null;
        _packages.Clear();
        _pushDelay = 0;
        _imports.Clear();
        _pullDraft = "";
        _pullMode = "";
    }

    private void GitSend(GizmoHubRequest request)
    {
        request.Token = --_gitSerial;
        _gitPending = request;
        OnHub?.Invoke(request);
    }

    private void PushBatch()
    {
        if (_remote == null || _stage.Count == 0 || _watching)
            return;
        var count = 0;
        var size = 0;
        foreach (var file in _stage)
        {
            if (count == GizmoHubRequest.PushBatch || size + file.Text.Length > GizmoProject.MaxSource)
                break;
            size += file.Text.Length;
            count++;
        }
        GitSend(new("push") { Repo = _remote.Id, Version = _remote.Version, Changes = _stage.Take(count).ToArray() });
    }

    internal bool GitCommand(string line)
    {
        var words = new List<string>();
        var start = 0;
        var quoted = false;
        for (var i = 0; i <= line.Length; i++)
        {
            if (i < line.Length && line[i] == '"')
                quoted = !quoted;
            if (i < line.Length && (quoted || line[i] != ' '))
                continue;
            if (i > start)
                words.Add(line[start..i].Trim('"'));
            start = i + 1;
        }
        if (words.Count == 0)
            return false;
        if (words[0] == "git" || words[0] == "hub" && words.Count > 1)
        {
            words.RemoveAt(0);
            if (words.Count == 0)
                words.Add("help");
        }
        var verb = words[0];
        if (verb is not ("init" or "use" or "add" or "status" or "reset" or "push" or "push!" or "pull" or "pull!" or "libs" or "drop" or "help"))
            return false;
        if (verb == "help" && !line.StartsWith("git ", StringComparison.Ordinal) && !line.StartsWith("hub ", StringComparison.Ordinal))
            return false;
        if (_watching)
            return true;
        if (_gitPending != null || _pushDelay > 0)
        {
            Echo(GitText("waiting"));
            return true;
        }
        var arg = words.Count > 1 ? words[1] : "";
        if (quoted || words.Count > 5)
        {
            Echo("git help");
            return true;
        }
        switch (verb)
        {
            case "init" or "use" when words.Count == 2 && arg.Length is > 0 and <= 40:
                if (_stage.Count > 0 && (verb == "init" || _remote?.Title != arg))
                {
                    Echo(GitText("staged"));
                    break;
                }
                GitSend(verb == "init" ? new("new") { Name = arg, Sync = true } : new("use") { Remote = arg });
                break;
            case "status":
                Echo(_remote == null ? GitText("first") : $"{_remote.Author}/{_remote.Title}   r{_remote.Version}");
                foreach (var item in _stage)
                    Echo($"+ {item.Kind}   {item.Name}   {item.Text.Length}");
                if (_stage.Count == 0)
                    Echo(GitText("clean"));
                break;
            case "reset" when words.Count == 1:
                _stage.Clear();
                Echo(GitText("clean"));
                break;
            case "add" when words.Count is 2 or 3:
            {
                if (_remote == null)
                {
                    Echo(GitText("first"));
                    break;
                }
                var kind = words.Count == 3 ? arg : DraftKind;
                var name = words[^1];
                var text = _editor.Text;
                if (kind == "ui" && !_editor.Panel)
                    text = LayoutSource;
                else if (kind == "code" && _editor.Panel)
                    text = _boardBuffer;
                else if (kind != DraftKind && kind != "lib")
                {
                    Echo("add [code|ui|lib|game] name");
                    break;
                }
                if (kind == "lib" && !GizmoLibrary.Nugget(name, text))
                {
                    Echo(GitText("liberror"));
                    break;
                }
                if (name.Length is 0 or > 40 || !GizmoLayout.PlainText(name) || string.IsNullOrWhiteSpace(text) ||
                    text.Length > GizmoProject.MaxSource)
                {
                    Echo(GitText("invalid"));
                    break;
                }
                _stage.RemoveAll(f => f.Kind == kind && f.Name == name);
                _stage.Add(new(name, kind, text));
                Echo($"+ {kind}  {name}  ({text.Length})");
                break;
            }
            case "push" or "push!" when words.Count == 1:
                if (_remote == null)
                    Echo(GitText("first"));
                else if (_stage.Count == 0)
                    Echo(GitText("clean"));
                else if (_remote.Shared && verb != "push!")
                    Echo(GitText("push-public"));
                else
                    PushBatch();
                break;
            case "libs" when words.Count == 1:
                GitSend(new("libs"));
                break;
            case "drop" when words.Count == 2:
                GitSend(new("drop") { Name = arg });
                break;
            case "pull" or "pull!" when words.Count > 1:
            {
                var query = new GizmoHubRequest("fetch") { Replace = verb == "pull!" };
                var index = 1;
                if (arg.Contains('/'))
                {
                    var path = arg.Split('/');
                    if (path.Length != 2 || path[0].Length is 0 or > 64 || path[1].Length is 0 or > 40)
                    {
                        Echo("pull author/repo [kind] name [v3]");
                        break;
                    }
                    query.Author = path[0];
                    query.Remote = path[1];
                    index++;
                }
                else if (_remote != null)
                    query.Repo = _remote.Id;
                else
                {
                    Echo(GitText("first"));
                    break;
                }
                query.Kind = query.Remote.Length > 0 ? "lib" : DraftKind;
                if (index + 1 < words.Count && words[index] is "code" or "lib" or "ui" or "game" or "map" or "board")
                    query.Kind = words[index++];
                if (index >= words.Count || words[index].Length is 0 or > 40 || words.Count > index + 2 ||
                    words.Count == index + 2 && (!words[^1].StartsWith('v') ||
                        !int.TryParse(words[^1].AsSpan(1), out query.Revision) || query.Revision <= 0))
                {
                    Echo("pull [author/repo] [kind] name [v3]");
                    break;
                }
                query.Name = words[index];
                if (query.Kind != "lib" && !query.Replace && _editor.Text != "")
                {
                    Echo(GitText("pull-draft"));
                    break;
                }
                _pullDraft = _editor.Text;
                _pullMode = DraftKind;
                GitSend(query);
                break;
            }
            default:
                Echo("init name   use name   status   reset   libs");
                Echo("add [code|ui|game|lib] name    push");
                Echo("pull [author/repo] [kind] name [v3]");
                Echo("pull Astra/math points v3    drop points");
                break;
        }
        return true;
    }

    private bool GitResult(GizmoHubResult result)
    {
        if (_gitPending is not { } sent || result.Token != sent.Token || result.Action != sent.Action)
            return false;
        if (result.MorePackages)
            return true;
        _gitPending = null;
        if (result.Error != "")
        {
            Echo(GizmoHubWindow.ErrorText(result));
            return true;
        }
        if (sent.Action is "new" or "use" or "push")
        {
            _remote = result.Cards.Single();
            if (sent.Action == "push")
            {
                _stage.RemoveRange(0, sent.Changes.Length);
                if (_stage.Count != 0)
                    _pushDelay = 0.4f;
            }
            Echo($"{_remote.Author}/{_remote.Title}   r{_remote.Version}   {_remote.Files} {GitText("files")}");
        }
        else if (sent.Action == "fetch" && sent.Kind != "lib")
        {
            if (_editor.Text != _pullDraft || DraftKind != _pullMode || !LoadHubFile(result))
                Echo(GitText("incompatible"));
        }
        else if (sent.Action == "drop")
            Echo("drop " + sent.Name);
        else if (_packages.Count == 0)
            Echo(GitText("nolibs"));
        else
        {
            foreach (var p in _packages.Where(p => sent.Action == "libs" || p.Name == sent.Name))
                Echo($"{p.Author}/{p.Title}   v{p.Revision}   include {p.Name}");
        }
        return true;
    }
}
