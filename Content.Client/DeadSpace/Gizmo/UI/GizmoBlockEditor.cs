// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed class GizmoBlockEditor : BoxContainer
{
    private readonly BoxContainer _rows;
    private readonly Label _preview;
    private readonly OptionButton _templates;
    private Button? _fire;
    private List<GizmoBlock> _blocks = new();
    private List<GizmoTerminalPartInfo> _parts = new();
    private int _selected = -1;
    private bool _hacked;

    public event Action? Changed;

    public List<GizmoBlock> Blocks => _blocks;

    private static readonly GizmoBlockKind[] Palette =
    {
        GizmoBlockKind.Event, GizmoBlockKind.If, GizmoBlockKind.Else, GizmoBlockKind.Set, GizmoBlockKind.Add,
        GizmoBlockKind.Out, GizmoBlockKind.Toggle, GizmoBlockKind.Say, GizmoBlockKind.Show, GizmoBlockKind.Beep,
        GizmoBlockKind.Timer, GizmoBlockKind.Drive, GizmoBlockKind.Stop, GizmoBlockKind.Send, GizmoBlockKind.Tune,
        GizmoBlockKind.Pulse, GizmoBlockKind.Play, GizmoBlockKind.Point, GizmoBlockKind.Pull, GizmoBlockKind.Release,
        GizmoBlockKind.Target, GizmoBlockKind.Door, GizmoBlockKind.Dispense, GizmoBlockKind.Pay, GizmoBlockKind.Fire,
    };

    private static readonly string[] Templates = { "flashlight", "alarm", "guard", "companion" };

    public GizmoBlockEditor()
    {
        Orientation = LayoutOrientation.Vertical;
        SeparationOverride = 4;
        VerticalExpand = true;
        HorizontalExpand = true;

        var palette = new GridContainer { Columns = 7, HorizontalExpand = true };
        foreach (var kind in Palette)
        {
            var button = new Button { Text = "+ " + Loc.GetString("gizmo-block-" + kind.ToString().ToLowerInvariant()), HorizontalExpand = true };
            button.ModulateSelfOverride = KindColor(kind).WithAlpha(1f);
            var captured = kind;
            button.OnPressed += _ => Add(captured);
            if (kind == GizmoBlockKind.Fire)
            {
                button.Visible = false;
                _fire = button;
            }
            palette.AddChild(button);
        }

        _templates = new OptionButton { HorizontalExpand = true };
        _templates.AddItem(Loc.GetString("gizmo-template-pick"), 0);
        for (var i = 0; i < Templates.Length; i++)
            _templates.AddItem(Loc.GetString("gizmo-template-" + Templates[i]), i + 1);
        _templates.OnItemSelected += args =>
        {
            if (args.Id > 0)
                ApplyTemplate(Templates[args.Id - 1]);
            _templates.SelectId(0);
        };
        palette.AddChild(_templates);
        AddChild(palette);

        var scroll = new ScrollContainer { VerticalExpand = true, HScrollEnabled = false };
        _rows = new BoxContainer { Orientation = LayoutOrientation.Vertical, SeparationOverride = 2 };
        scroll.AddChild(_rows);
        AddChild(scroll);

        AddChild(new Label { Text = Loc.GetString("gizmo-block-preview"), FontColorOverride = Color.Gray });
        var previewScroll = new ScrollContainer { MinHeight = 110, HScrollEnabled = true };
        _preview = new Label { FontColorOverride = Color.FromHex("#9cffb0") };
        previewScroll.AddChild(_preview);
        AddChild(previewScroll);
    }

    public void SetParts(List<GizmoTerminalPartInfo> parts, bool hacked)
    {
        _parts = parts;
        _hacked = hacked;
        if (_fire != null)
            _fire.Visible = hacked;
        Rebuild();
    }

    public void Load(string data)
    {
        _blocks = GizmoBlocks.Deserialize(data);
        _selected = _blocks.Count - 1;
        Rebuild();
    }

    public string Serialize() => GizmoBlocks.Serialize(_blocks);

    private static Color KindColor(GizmoBlockKind kind)
    {
        return kind switch
        {
            GizmoBlockKind.Event => Color.FromHex("#8a5cd6"),
            GizmoBlockKind.If or GizmoBlockKind.Else or GizmoBlockKind.Stop => Color.FromHex("#d68a2e"),
            GizmoBlockKind.Set or GizmoBlockKind.Add => Color.FromHex("#3aa65a"),
            GizmoBlockKind.Timer => Color.FromHex("#2ea3a6"),
            GizmoBlockKind.Drive or GizmoBlockKind.Pull or GizmoBlockKind.Release => Color.FromHex("#a63a5a"),
            GizmoBlockKind.Send or GizmoBlockKind.Tune or GizmoBlockKind.Pulse => Color.FromHex("#2e8aa6"),
            GizmoBlockKind.Door or GizmoBlockKind.Dispense or GizmoBlockKind.Pay or GizmoBlockKind.Target => Color.FromHex("#8a7a2e"),
            GizmoBlockKind.Fire => Color.FromHex("#b02020"),
            _ => Color.FromHex("#3a7ad6"),
        };
    }

    private void Add(GizmoBlockKind kind)
    {
        var block = new GizmoBlock { Kind = kind };
        if (kind == GizmoBlockKind.Event)
        {
            block.Depth = 0;
            block.A = "start";
            _blocks.Add(block);
            _selected = _blocks.Count - 1;
        }
        else
        {
            if (_blocks.Count == 0)
            {
                _blocks.Add(new GizmoBlock { Kind = GizmoBlockKind.Event, A = "start" });
                _selected = 0;
            }

            var anchor = _selected >= 0 && _selected < _blocks.Count ? _blocks[_selected] : _blocks[^1];
            block.Depth = anchor.Opens || anchor.Kind == GizmoBlockKind.Else ? anchor.Depth + 1 : Math.Max(1, anchor.Depth);
            if (kind == GizmoBlockKind.Else)
                block.Depth = Math.Max(1, block.Depth - 1);
            block.A = DefaultPart(kind);
            block.B = kind switch
            {
                GizmoBlockKind.If => "==",
                GizmoBlockKind.Drive => "follow",
                GizmoBlockKind.Out or GizmoBlockKind.Set or GizmoBlockKind.Add => "1",
                GizmoBlockKind.Timer => "5",
                GizmoBlockKind.Tune => "1459",
                GizmoBlockKind.Play => "beep",
                GizmoBlockKind.Say or GizmoBlockKind.Show or GizmoBlockKind.Send => Loc.GetString("gizmo-block-default-text"),
                _ => "",
            };
            if (kind == GizmoBlockKind.Door)
                block.A = "toggle";
            if (kind == GizmoBlockKind.Target)
                block.A = "nearest";
            if (kind == GizmoBlockKind.Pay)
                block.A = "10";
            if (kind == GizmoBlockKind.If)
            {
                block.A = "x";
                block.C = "1";
            }

            if (kind is GizmoBlockKind.Set or GizmoBlockKind.Add)
                block.A = "x";
            if (kind == GizmoBlockKind.Timer)
                block.A = "t";

            var at = Math.Min(_blocks.Count, _blocks.IndexOf(anchor) + 1);
            _blocks.Insert(at, block);
            _selected = at;
        }

        Rebuild();
    }

    private string DefaultPart(GizmoBlockKind kind)
    {
        var roles = Roles(kind);
        return roles.Length == 0 ? "" : _parts.FirstOrDefault(p => p.Linked && roles.Contains(p.Role))?.Name ?? "";
    }

    private GizmoPartRole[] Roles(GizmoBlockKind kind)
    {
        return kind switch
        {
            GizmoBlockKind.Out => _hacked
                ? new[] { GizmoPartRole.Light, GizmoPartRole.Usb, GizmoPartRole.Shocker, GizmoPartRole.Heater, GizmoPartRole.Flasher, GizmoPartRole.Charge }
                : new[] { GizmoPartRole.Light, GizmoPartRole.Usb },
            GizmoBlockKind.Toggle => new[] { GizmoPartRole.Light },
            GizmoBlockKind.Send => new[] { GizmoPartRole.Radio, GizmoPartRole.Wireless },
            GizmoBlockKind.Tune => new[] { GizmoPartRole.Radio },
            GizmoBlockKind.Pulse => new[] { GizmoPartRole.StationLink },
            GizmoBlockKind.Play => new[] { GizmoPartRole.SoundBank },
            GizmoBlockKind.Point => new[] { GizmoPartRole.LaserPointer },
            GizmoBlockKind.Pull or GizmoBlockKind.Release => new[] { GizmoPartRole.Puller },
            GizmoBlockKind.Say or GizmoBlockKind.Beep => new[] { GizmoPartRole.Speaker },
            GizmoBlockKind.Show => new[] { GizmoPartRole.Display },
            GizmoBlockKind.Drive => new[] { GizmoPartRole.Motor },
            _ => Array.Empty<GizmoPartRole>(),
        };
    }

    private void Rebuild()
    {
        _rows.RemoveAllChildren();
        for (var i = 0; i < _blocks.Count; i++)
            _rows.AddChild(Row(i));
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        _preview.Text = GizmoBlocks.Generate(_blocks);
        Changed?.Invoke();
    }

    private Control Row(int index)
    {
        var block = _blocks[index];
        var color = KindColor(block.Kind);
        var panel = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat
            {
                BackgroundColor = index == _selected ? color : color.WithAlpha(0.55f),
                BorderColor = index == _selected ? Color.White : color,
                BorderThickness = new Thickness(index == _selected ? 2 : 1),
            },
            Margin = new Thickness(block.Depth * 22, 0, 0, 0),
        };

        var row = new BoxContainer { Orientation = LayoutOrientation.Horizontal, SeparationOverride = 4, Margin = new Thickness(4, 2) };
        var select = new Button { Text = Loc.GetString("gizmo-block-" + block.Kind.ToString().ToLowerInvariant()), MinWidth = 96 };
        select.OnPressed += _ =>
        {
            _selected = index;
            Rebuild();
        };
        row.AddChild(select);

        switch (block.Kind)
        {
            case GizmoBlockKind.Event:
                row.AddChild(Choice(GizmoBlocks.Events, block.A, v =>
                {
                    block.A = v;
                    block.B = EventRoles(v) is { Length: > 0 } eventRoles
                        ? _parts.FirstOrDefault(p => p.Linked && eventRoles.Contains(p.Role))?.Name ?? ""
                        : v == "timer" ? "t" : "";
                    Rebuild();
                }, "gizmo-event-"));
                if (EventRoles(block.A) is { Length: > 0 } roles)
                {
                    row.AddChild(PartChoice(roles, block.B, v => block.B = v));
                }
                else if (block.A == "timer")
                {
                    row.AddChild(Field(block.B, v => block.B = v, "gizmo-block-hint-name"));
                }

                break;
            case GizmoBlockKind.If:
                row.AddChild(Field(block.A, v => block.A = v, "gizmo-block-hint-operand"));
                row.AddChild(Choice(GizmoBlocks.Comparisons, block.B, v => block.B = v, null));
                row.AddChild(Field(block.C, v => block.C = v, "gizmo-block-hint-operand"));
                row.AddChild(new Label { Text = Loc.GetString("gizmo-block-then") });
                break;
            case GizmoBlockKind.Set:
            case GizmoBlockKind.Add:
                row.AddChild(Field(block.A, v => block.A = v, "gizmo-block-hint-name"));
                row.AddChild(new Label { Text = block.Kind == GizmoBlockKind.Set ? "=" : "+=" });
                row.AddChild(Field(block.B, v => block.B = v, "gizmo-block-hint-operand"));
                break;
            case GizmoBlockKind.Out:
                row.AddChild(PartChoice(Roles(block.Kind), block.A, v => block.A = v));
                row.AddChild(Field(block.B, v => block.B = v, "gizmo-block-hint-operand"));
                break;
            case GizmoBlockKind.Toggle:
            case GizmoBlockKind.Beep:
                row.AddChild(PartChoice(Roles(block.Kind), block.A, v => block.A = v));
                break;
            case GizmoBlockKind.Say:
            case GizmoBlockKind.Show:
                row.AddChild(PartChoice(Roles(block.Kind), block.A, v => block.A = v));
                row.AddChild(Field(block.B, v => block.B = v, "gizmo-block-hint-text", 260));
                break;
            case GizmoBlockKind.Timer:
                row.AddChild(Field(block.A, v => block.A = v, "gizmo-block-hint-name"));
                row.AddChild(Field(block.B, v => block.B = v, "gizmo-block-hint-seconds"));
                break;
            case GizmoBlockKind.Drive:
                row.AddChild(PartChoice(Roles(block.Kind), block.A, v => block.A = v));
                var modes = _hacked ? GizmoBlocks.DriveModes : GizmoBlocks.DriveModes.Where(m => m != "attack").ToArray();
                row.AddChild(Choice(modes, block.B, v => block.B = v, "gizmo-drive-"));
                break;
            case GizmoBlockKind.Send:
                row.AddChild(PartChoice(Roles(block.Kind), block.A, v => block.A = v));
                row.AddChild(Field(block.B, v => block.B = v, "gizmo-block-hint-text", 220));
                break;
            case GizmoBlockKind.Tune:
                row.AddChild(PartChoice(Roles(block.Kind), block.A, v => block.A = v));
                row.AddChild(Field(block.B, v => block.B = v, "gizmo-block-hint-frequency"));
                break;
            case GizmoBlockKind.Pulse:
            case GizmoBlockKind.Point:
            case GizmoBlockKind.Pull:
            case GizmoBlockKind.Release:
                row.AddChild(PartChoice(Roles(block.Kind), block.A, v => block.A = v));
                break;
            case GizmoBlockKind.Play:
                row.AddChild(PartChoice(Roles(block.Kind), block.A, v => block.A = v));
                row.AddChild(Choice(GizmoParser.Sounds, block.B, v => block.B = v, "gizmo-sound-"));
                break;
            case GizmoBlockKind.Door:
                row.AddChild(Choice(GizmoParser.DoorModes, block.A, v => block.A = v, "gizmo-door-"));
                break;
            case GizmoBlockKind.Target:
                row.AddChild(Choice(GizmoParser.TargetModes, block.A, v => block.A = v, "gizmo-target-"));
                break;
            case GizmoBlockKind.Pay:
                row.AddChild(Field(block.A, v => block.A = v, "gizmo-block-hint-operand"));
                break;
        }

        var spacer = new Control { HorizontalExpand = true };
        row.AddChild(spacer);
        row.AddChild(Small("▲", () => Move(index, -1)));
        row.AddChild(Small("▼", () => Move(index, 1)));
        if (block.Kind != GizmoBlockKind.Event)
        {
            row.AddChild(Small("◀", () => Indent(index, -1)));
            row.AddChild(Small("▶", () => Indent(index, 1)));
        }

        row.AddChild(Small("✕", () => Remove(index)));
        panel.AddChild(row);
        return panel;
    }

    private static GizmoPartRole[] EventRoles(string ev)
    {
        return ev switch
        {
            "press" => new[] { GizmoPartRole.Button },
            "sense" => new[] { GizmoPartRole.Sensor },
            "hear" => new[] { GizmoPartRole.Microphone },
            "signal" => new[] { GizmoPartRole.Radio, GizmoPartRole.Wireless, GizmoPartRole.StationLink },
            "type" => new[] { GizmoPartRole.Keyboard },
            _ => Array.Empty<GizmoPartRole>(),
        };
    }

    private string FirstPart(GizmoPartRole role) => _parts.FirstOrDefault(p => p.Linked && p.Role == role)?.Name ?? "";

    private Button Small(string text, Action act)
    {
        var button = new Button { Text = text, MinWidth = 26 };
        button.OnPressed += _ => act();
        return button;
    }

    private LineEdit Field(string value, Action<string> set, string hint, int width = 110)
    {
        var edit = new LineEdit { Text = value, MinWidth = width, PlaceHolder = Loc.GetString(hint) };
        edit.OnTextChanged += args =>
        {
            set(args.Text);
            UpdatePreview();
        };
        return edit;
    }

    private OptionButton Choice(IReadOnlyList<string> values, string current, Action<string> set, string? locPrefix)
    {
        var option = new OptionButton { MinWidth = 110 };
        for (var i = 0; i < values.Count; i++)
        {
            option.AddItem(locPrefix == null ? values[i] : Loc.GetString(locPrefix + values[i]), i);
            if (values[i] == current)
                option.SelectId(i);
        }

        option.OnItemSelected += args =>
        {
            option.SelectId(args.Id);
            set(values[args.Id]);
            UpdatePreview();
        };
        return option;
    }

    private OptionButton PartChoice(GizmoPartRole[] roles, string current, Action<string> set)
    {
        var names = _parts.Where(p => p.Linked && roles.Contains(p.Role)).Select(p => p.Name).ToList();
        if (current.Length > 0 && !names.Contains(current))
            names.Insert(0, current);
        if (names.Count == 0)
            names.Add("");

        var option = Choice(names, current, set, null);
        if (current.Length == 0 && names[0].Length > 0)
            set(names[0]);
        return option;
    }

    private void Move(int index, int delta)
    {
        var target = index + delta;
        if (target < 0 || target >= _blocks.Count)
            return;
        (_blocks[index], _blocks[target]) = (_blocks[target], _blocks[index]);
        _selected = target;
        Rebuild();
    }

    private void Indent(int index, int delta)
    {
        var block = _blocks[index];
        block.Depth = Math.Clamp(block.Depth + delta, 1, 12);
        _selected = index;
        Rebuild();
    }

    private void Remove(int index)
    {
        _blocks.RemoveAt(index);
        _selected = Math.Min(_selected, _blocks.Count - 1);
        Rebuild();
    }

    private void ApplyTemplate(string template)
    {
        string Part(GizmoPartRole role, string fallback) => FirstPart(role) is { Length: > 0 } name ? name : fallback;

        var button = Part(GizmoPartRole.Button, "button1");
        var light = Part(GizmoPartRole.Light, "light1");
        var speaker = Part(GizmoPartRole.Speaker, "speaker1");
        var sensor = Part(GizmoPartRole.Sensor, "sensor1");
        var motor = Part(GizmoPartRole.Motor, "motor1");
        var display = Part(GizmoPartRole.Display, "display1");

        _blocks = template switch
        {
            "flashlight" => new List<GizmoBlock>
            {
                new() { Kind = GizmoBlockKind.Event, A = "press", B = button },
                new() { Depth = 1, Kind = GizmoBlockKind.Toggle, A = light },
            },
            "alarm" => new List<GizmoBlock>
            {
                new() { Kind = GizmoBlockKind.Event, A = "press", B = button },
                new() { Depth = 1, Kind = GizmoBlockKind.Show, A = display, B = Loc.GetString("gizmo-template-alarm-set") },
                new() { Depth = 1, Kind = GizmoBlockKind.Timer, A = "wake", B = "60" },
                new() { Kind = GizmoBlockKind.Event, A = "timer", B = "wake" },
                new() { Depth = 1, Kind = GizmoBlockKind.Beep, A = speaker },
                new() { Depth = 1, Kind = GizmoBlockKind.Say, A = speaker, B = Loc.GetString("gizmo-template-alarm-ring") },
            },
            "guard" => new List<GizmoBlock>
            {
                new() { Kind = GizmoBlockKind.Event, A = "sense", B = sensor },
                new() { Depth = 1, Kind = GizmoBlockKind.Add, A = "visits", B = "1" },
                new() { Depth = 1, Kind = GizmoBlockKind.Beep, A = speaker },
                new() { Depth = 1, Kind = GizmoBlockKind.Show, A = display, B = "visits" },
            },
            "companion" => new List<GizmoBlock>
            {
                new() { Kind = GizmoBlockKind.Event, A = "start" },
                new() { Depth = 1, Kind = GizmoBlockKind.Drive, A = motor, B = "follow" },
                new() { Kind = GizmoBlockKind.Event, A = "press", B = button },
                new() { Depth = 1, Kind = GizmoBlockKind.If, A = "mode", B = "==", C = "0" },
                new() { Depth = 2, Kind = GizmoBlockKind.Set, A = "mode", B = "1" },
                new() { Depth = 2, Kind = GizmoBlockKind.Drive, A = motor, B = "stop" },
                new() { Depth = 1, Kind = GizmoBlockKind.Else },
                new() { Depth = 2, Kind = GizmoBlockKind.Set, A = "mode", B = "0" },
                new() { Depth = 2, Kind = GizmoBlockKind.Drive, A = motor, B = "follow" },
            },
            _ => _blocks,
        };

        _selected = _blocks.Count - 1;
        Rebuild();
    }
}
