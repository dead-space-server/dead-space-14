// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Robust.Shared.Maths;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed class GizmoScopeBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private GizmoScopeWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<GizmoScopeWindow>();
        _window.Command += step => SendMessage(new GizmoScopeCommand(step));
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);
        if (message is GizmoScopeFrame frame)
            _window?.Display(frame);
    }
}

public sealed class GizmoScopeWindow : GizmoLabWindow
{
    public event Action<bool>? Command;
    private readonly Label _status = new() { HorizontalExpand = true, FontColorOverride = GizmoChrome.Mint };
    private readonly Label _error = new() { FontColorOverride = GizmoChrome.Gold, ClipText = true };
    private readonly GizmoLabButton _pause = new(true);
    private readonly Label _variables = new();
    private readonly LayoutContainer _photo = new() { SetSize = new Vector2(208, 208), Visible = false };
    private string _lastPhoto = "";
    private readonly Label _pins = new();
    private readonly Label _trace = new();
    private readonly BoxContainer _code = new() { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 2 };
    private string _last = "";

    public GizmoScopeWindow()
    {
        Title = Loc.GetString("gizmo-scope-title");
        MinSize = SetSize = new Vector2(830, 565);
        var root = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 8 };
        Contents.AddChild(root);
        var bar = new BoxContainer { SeparationOverride = 8 };
        bar.AddChild(_status);
        _pause.OnPressed += _ => Command?.Invoke(false);
        bar.AddChild(_pause);
        var step = new GizmoLabButton { Text = Loc.GetString("gizmo-scope-step") };
        step.OnPressed += _ => Command?.Invoke(true);
        bar.AddChild(step);
        root.AddChild(bar);
        var middle = new BoxContainer { VerticalExpand = true, SeparationOverride = 10 };
        root.AddChild(middle);
        var left = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, HorizontalExpand = true };
        var right = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SetWidth = 280 };
        middle.AddChild(left);
        middle.AddChild(right);
        Panel(left, "gizmo-scope-code", _code, 3);
        Panel(left, "gizmo-scope-trace", _trace, 1);
        Panel(right, "gizmo-scope-vars", _variables, 1);
        right.AddChild(_photo);
        Panel(right, "gizmo-scope-pins", _pins, 1);
        root.AddChild(_error);
    }

    private static void Panel(BoxContainer column, string title, Control body, float stretch)
    {
        column.AddChild(GizmoChrome.Header(Loc.GetString(title)));
        var scroll = new ScrollContainer { VerticalExpand = true, SizeFlagsStretchRatio = stretch };
        scroll.AddChild(body);
        column.AddChild(scroll);
    }

    public void Display(GizmoScopeFrame frame)
    {
        _pause.Text = Loc.GetString(frame.Paused ? "gizmo-scope-resume" : "gizmo-scope-pause");
        var line = frame.Lines.LastOrDefault();
        var fn = frame.Functions.LastOrDefault();
        _status.Text = $"{frame.LastEvent}  {fn}  L{line}    CPU {frame.Remaining}/{frame.Capacity}   VAR {frame.Memory}   DROP {frame.Dropped}";
        _variables.Text = string.Join("\n", frame.Variables);
        _pins.Text = string.Join("\n", frame.MapRows.Concat(frame.Profile).Concat(frame.Pins));
        var photo = string.Join("|", frame.Photograph);
        if (_lastPhoto != photo)
        {
            _lastPhoto = photo;
            _photo.RemoveAllChildren();
            _photo.Visible = photo != "";
            var sprites = IoCManager.Resolve<IEntitySystemManager>().GetEntitySystem<Robust.Client.GameObjects.SpriteSystem>();
            foreach (var item in frame.Photograph)
            {
                var fields = item.Split(' ');
                if (fields.Length != 3 || !int.TryParse(fields[1], out var x) || !int.TryParse(fields[2], out var y))
                    continue;
                var icon = new TextureRect { Texture = sprites.GetPrototypeIcon(fields[0]).Default, SetSize = new Vector2(24, 24),
                    Stretch = TextureRect.StretchMode.KeepAspectCentered };
                _photo.AddChild(icon);
                LayoutContainer.SetPosition(icon, new Vector2(92 + x, 92 - y));
            }
        }
        _trace.Text = string.Join("\n", frame.Lines.Select((n, i) => $"L{n}   {frame.Functions[i]}").Reverse());
        _error.Text = frame.Error;
        _error.Visible = frame.Error.Length != 0;
        var peak = frame.Costs.Values.DefaultIfEmpty(1).Max();
        var key = line + ":" + frame.Source + ":" + string.Join(",", frame.Heat.Values) + ":" + string.Join(",", frame.Costs.Values);
        if (_last == key)
            return;
        _last = key;
        _code.RemoveAllChildren();
        var source = frame.Source.Replace("\r", "").Split('\n');
        var start = Math.Max(0, Math.Min(source.Length - 13, line - 6));
        for (var i = start; i < Math.Min(source.Length, start + 13); i++)
        {
            var active = i + 1 == line;
            var hits = frame.Heat.GetValueOrDefault(i + 1);
            var cost = frame.Costs.GetValueOrDefault(i + 1);
            _code.AddChild(new Label
            {
                Text = $"{(active ? "▶" : " ")} {i + 1,3}  {hits,5}× {cost,6} ops  {source[i]}",
                FontColorOverride = active ? GizmoChrome.Mint : cost >= peak * 0.75 ? Color.Salmon : hits > 0 ? GizmoChrome.Gold : GizmoChrome.Text,
            });
        }
    }
}
