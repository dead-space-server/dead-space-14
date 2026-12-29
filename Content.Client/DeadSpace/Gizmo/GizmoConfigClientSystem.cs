// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Client.DeadSpace.Gizmo.UI;
using Robust.Shared.Maths;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Gizmo;

public sealed partial class GizmoConfigClientSystem : EntitySystem
{
    private GizmoConfigWindow? _window;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<GizmoConfigSheet>(Open);
        SubscribeNetworkEvent<GizmoConfigResult>(msg => _window?.Result(msg));
    }

    private void Open(GizmoConfigSheet sheet)
    {
        _window?.Close();
        var window = new GizmoConfigWindow(sheet);
        _window = window;
        window.Save += msg => RaiseNetworkEvent(msg);
        window.OnClose += () =>
        {
            if (_window == window)
                _window = null;
        };
        window.OpenCentered();
    }

    public override void Shutdown()
    {
        _window?.Close();
        base.Shutdown();
    }
}

internal sealed class GizmoConfigWindow : GizmoLabWindow
{
    private readonly Label _notice = new() { FontColorOverride = GizmoChrome.Gold };
    private readonly int _ticket;
    private uint _reset;
    public event Action<GizmoConfigSave>? Save;
    private static string L(string key) => Loc.GetString("gizmo-settings-" + key);

    public GizmoConfigWindow(GizmoConfigSheet sheet)
    {
        _ticket = sheet.Ticket;
        Title = L("title");
        var fields = sheet.Fields;
        var reads = new List<Func<string>>();
        var resets = new List<Action>();
        MinSize = new Vector2(490, 260);
        SetSize = new Vector2(560, Math.Clamp(245 + fields.Length * 42, 290, 670));
        var body = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 6 };
        Contents.AddChild(body);
        var scroll = new ScrollContainer { VerticalExpand = true, HScrollEnabled = false };
        var rows = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, HorizontalExpand = true, SeparationOverride = 5 };
        scroll.AddChild(rows);
        if (fields.Length != 0)
        {
            body.AddChild(GizmoChrome.Header(L("parameters")));
            body.AddChild(scroll);
        }
        for (var i = 0; i < fields.Length; i++)
        {
            var field = fields[i];
            var bit = 1u << i;
            var row = new BoxContainer { SeparationOverride = 8 };
            rows.AddChild(row);
            row.AddChild(new Label { Text = field.Name, MinWidth = 160, MaxWidth = 160, ClipText = true, ToolTip = field.Name });
            Action restore;
            if (field.Kind == "bool")
            {
                var check = new CheckBox { Text = L("enabled"), Pressed = field.Value == "1", HorizontalExpand = true };
                check.OnToggled += _ => _reset &= ~bit;
                reads.Add(() => check.Pressed ? "1" : "0");
                row.AddChild(check);
                restore = () => check.Pressed = field.Default == "1";
            }
            else
            {
                var input = new LineEdit { Text = field.Value, HorizontalExpand = true, IsValid = s => s.Length <= 80 };
                input.OnTextChanged += _ => _reset &= ~bit;
                reads.Add(() => input.Text);
                row.AddChild(input);
                restore = () => input.Text = field.Default;
            }
            void Reset()
            {
                restore();
                _reset |= bit;
            }
            resets.Add(Reset);
            var reset = new GizmoLabButton { Text = L("reset"), ToolTip = field.Default };
            reset.OnPressed += _ => Reset();
            row.AddChild(reset);
        }

        if (fields.Length != 0)
        {
            var bar = new BoxContainer { SeparationOverride = 8 };
            body.AddChild(bar);
            var reset = new GizmoLabButton { Text = L("defaults") };
            reset.OnPressed += _ => resets.ForEach(resetField => resetField());
            bar.AddChild(reset);
            var save = new GizmoLabButton(true) { Text = L("apply"), HorizontalExpand = true };
            save.OnPressed += _ => Save?.Invoke(new GizmoConfigSave(_ticket, reads.Select(read => read()).ToArray(), _reset, ""));
            bar.AddChild(save);
        }
        body.AddChild(GizmoChrome.Header(L("hardware")));
        var command = new LineEdit { HorizontalExpand = true, PlaceHolder = "sirenlight=medical", IsValid = s => s.Length <= 120 };
        var run = new GizmoLabButton { Text = L("run") };
        run.OnPressed += _ =>
        {
            if (!string.IsNullOrWhiteSpace(command.Text))
                Save?.Invoke(new GizmoConfigSave(_ticket, [], 0, command.Text.Trim()));
        };
        body.AddChild(new BoxContainer { Children = { command, run } });
        if (sheet.Denied != "")
            body.AddChild(new Label { Text = L("denied") + " " + sheet.Denied, ClipText = true, ToolTip = sheet.Denied });
        body.AddChild(_notice);
    }

    public void Result(GizmoConfigResult msg)
    {
        if (msg.Ticket != _ticket)
            return;
        if (msg.Error == "")
            Close();
        else
            _notice.Text = msg.Error.StartsWith("field ", StringComparison.Ordinal)
                ? L("field") + " " + msg.Error[6..] : L(msg.Error);
    }
}
