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
    private readonly Label _previewTitle;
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
        GizmoBlockKind.Throw, GizmoBlockKind.Replay, GizmoBlockKind.Hand,
        GizmoBlockKind.Function, GizmoBlockKind.Call, GizmoBlockKind.Return,
        GizmoBlockKind.Target, GizmoBlockKind.Door, GizmoBlockKind.Dispense, GizmoBlockKind.Write, GizmoBlockKind.Fire,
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

        _previewTitle = new Label { Text = Loc.GetString("gizmo-block-preview") };
        AddChild(_previewTitle);
        var previewScroll = new ScrollContainer { MinHeight = 110, HScrollEnabled = true };
        _preview = new Label();
        RefreshTheme();
        previewScroll.AddChild(_preview);
        AddChild(previewScroll);
    }

    public void RefreshTheme()
    {
        _previewTitle.FontColorOverride = GizmoTermTheme.Accent;
        _preview.FontColorOverride = GizmoTermTheme.Get(GizmoInk.Code);
    }

    public void SetParts(List<GizmoTerminalPartInfo> parts, bool hacked)
    {
        _parts = parts;
        if (_hacked && !hacked && GizmoSafety.Restricted(GizmoBlocks.Generate(_blocks)))
        {
            _blocks.Clear();
            _selected = -1;
        }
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
            GizmoBlockKind.Drive or GizmoBlockKind.Pull or GizmoBlockKind.Release or GizmoBlockKind.Throw => Color.FromHex("#a63a5a"),
            GizmoBlockKind.Send or GizmoBlockKind.Tune or GizmoBlockKind.Pulse => Color.FromHex("#2e8aa6"),
            GizmoBlockKind.Door or GizmoBlockKind.Dispense or GizmoBlockKind.Write or GizmoBlockKind.Target => Color.FromHex("#8a7a2e"),
            GizmoBlockKind.Fire => Color.FromHex("#b02020"),
            _ => Color.FromHex("#3a7ad6"),
        };
    }

    private void Add(GizmoBlockKind kind)
    {
        if (_blocks.Count >= GizmoBlocks.MaxBlocks)
            return;
        var block = new GizmoBlock { Kind = kind };
        if (kind is GizmoBlockKind.Event or GizmoBlockKind.Function)
        {
            block.Depth = 0;
            block.A = kind == GizmoBlockKind.Event ? "start" : "myfunc";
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
                GizmoBlockKind.Hand => "grab",
                GizmoBlockKind.Out or GizmoBlockKind.Set or GizmoBlockKind.Add => "1",
                GizmoBlockKind.Timer => "5",
                GizmoBlockKind.Tune => "1459",
                GizmoBlockKind.Play => "beep",
                GizmoBlockKind.Say or GizmoBlockKind.Show or GizmoBlockKind.Send => Loc.GetString("gizmo-block-default-text"),
                _ => "",
            };
            if (kind == GizmoBlockKind.Hand)
                block.C = "1";
            if (kind == GizmoBlockKind.Call)
                block.A = _blocks.FirstOrDefault(b => b.Kind == GizmoBlockKind.Function)?.A ?? "myfunc";
            if (kind == GizmoBlockKind.Return)
                block.A = "0";
            if (kind == GizmoBlockKind.Door)
                block.A = "toggle";
            if (kind == GizmoBlockKind.Target)
                block.A = "nearest";
            if (kind == GizmoBlockKind.Write)
            {
                block.B = "key";
                block.C = "1";
            }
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
            GizmoBlockKind.Write => GizmoPartPrototype.Writable,
            GizmoBlockKind.Out => _hacked
                ? GizmoPartPrototype.Writable.Concat(new[] { GizmoPartRole.Shocker, GizmoPartRole.Heater, GizmoPartRole.Flasher, GizmoPartRole.Charge, GizmoPartRole.Trigger, GizmoPartRole.Ammo, GizmoPartRole.Servo, GizmoPartRole.Safety, GizmoPartRole.FanCharge }).ToArray()
                : GizmoPartPrototype.Writable,
            GizmoBlockKind.Toggle => new[] { GizmoPartRole.Light },
            GizmoBlockKind.Send => new[] { GizmoPartRole.Radio, GizmoPartRole.Wireless, GizmoPartRole.StationRadio },
            GizmoBlockKind.Tune => new[] { GizmoPartRole.Radio },
            GizmoBlockKind.Pulse => new[] { GizmoPartRole.StationLink },
            GizmoBlockKind.Play => new[] { GizmoPartRole.SoundBank },
            GizmoBlockKind.Point => new[] { GizmoPartRole.LaserPointer },
            GizmoBlockKind.Replay => new[] { GizmoPartRole.Recorder },
            GizmoBlockKind.Pull or GizmoBlockKind.Release => new[] { GizmoPartRole.Puller },
            GizmoBlockKind.Throw => new[] { GizmoPartRole.Puller, GizmoPartRole.Arm },
            GizmoBlockKind.Hand => new[] { GizmoPartRole.Arm },
            GizmoBlockKind.Say or GizmoBlockKind.Beep => new[] { GizmoPartRole.Speaker, GizmoPartRole.SpeechSynthesizer },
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
                BackgroundColor = Color.InterpolateBetween(Color.FromHex("#12151b"), color, index == _selected ? 0.55f : 0.32f),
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
            case GizmoBlockKind.Function:
            case GizmoBlockKind.Call:
                row.AddChild(Field(block.A, v => block.A = v, "gizmo-block-hint-name"));
                row.AddChild(Field(block.B, v => block.B = v, "gizmo-block-hint-args", 230));
                break;
            case GizmoBlockKind.Return:
                row.AddChild(Field(block.A, v => block.A = v, "gizmo-block-hint-operand"));
                break;
            case GizmoBlockKind.Hand:
                row.AddChild(PartChoice(Roles(block.Kind), block.A, v => block.A = v));
                row.AddChild(Choice(GizmoBlocks.HandCommands, block.B, v => block.B = v, null));
                row.AddChild(Field(block.C, v => block.C = v, "gizmo-block-slot"));
                break;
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
                DeviceFields(row, block);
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
            case GizmoBlockKind.Replay:
            case GizmoBlockKind.Throw:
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
            case GizmoBlockKind.Write:
                DeviceFields(row, block);
                break;
        }

        var spacer = new Control { HorizontalExpand = true };
        row.AddChild(spacer);
        row.AddChild(Small("▲", () => Move(index, -1)));
        row.AddChild(Small("▼", () => Move(index, 1)));
        if (block.Kind is not (GizmoBlockKind.Event or GizmoBlockKind.Function))
        {
            row.AddChild(Small("◀", () => Indent(index, -1)));
            row.AddChild(Small("▶", () => Indent(index, 1)));
        }

        row.AddChild(Small("✕", () => Remove(index)));
        panel.AddChild(row);
        return panel;
    }

    public static string[] OutputActions(GizmoPartRole role) => role switch
    {
        GizmoPartRole.Arm => new[] { "grab", "take", "drop", "insert", "use", "north", "east", "south", "west" },
        GizmoPartRole.Conveyor => new[] { "forward", "reverse", "stop" },
        GizmoPartRole.DoorControl => GizmoParser.DoorModes,
        GizmoPartRole.Recorder => new[] { "clear" },
        GizmoPartRole.Servo => new[] { "north", "east", "south", "west" },
        GizmoPartRole.Charge or GizmoPartRole.FanCharge => new[] { "disarm", "arm", "trigger" },
        _ => Array.Empty<string>(),
    };

    private static string[] WriteKeys(GizmoPartRole role) => role switch
    {
        GizmoPartRole.Arm => new[] { "rotate", "grab", "take", "drop", "insert", "use" },
        GizmoPartRole.Light => new[] { "color", "blink" },
        GizmoPartRole.Gps => new[] { "save", "point", "select", "clear", "receive" },
        GizmoPartRole.Keyboard => new[] { "prompt" },
        GizmoPartRole.StationRadio => new[] { "channel", "tts" },
        GizmoPartRole.SpeechSynthesizer => new[] { "voice", "whisper", "mute" },
        GizmoPartRole.Radio or GizmoPartRole.Wireless => new[] { "address", "to", "channel", "gps" },
        GizmoPartRole.Recorder => new[] { "clear" },
        GizmoPartRole.Hud => new[] { "color", "1", "2", "3", "4" },
        GizmoPartRole.Display => new[] { "1", "2", "3", "4" },
        GizmoPartRole.Intake => new[] { "filter" },
        GizmoPartRole.Machine or GizmoPartRole.Presence or GizmoPartRole.Conveyor => new[] { "face" },
        _ => Array.Empty<string>(),
    };

    private void DeviceFields(BoxContainer row, GizmoBlock block)
    {
        var roles = Roles(block.Kind);
        if (block.A.Length == 0)
            block.A = DefaultPart(block.Kind);

        row.AddChild(PartChoice(roles, block.A, name =>
        {
            block.A = name;
            Rebuild();
        }));

        var write = block.Kind == GizmoBlockKind.Write;
        var part = _parts.FirstOrDefault(p => p.Name == block.A && p.Linked && roles.Contains(p.Role));
        var field = Field(block.B, v => block.B = v, write ? "gizmo-block-hint-name" : "gizmo-block-hint-operand");
        if (part != null && (!part.Harmful || _hacked))
        {
            var choices = write ? WriteKeys(part.Role) : OutputActions(part.Role);
            if (choices.Length != 0)
            {
                var menu = new OptionButton { MinWidth = 112 };
                menu.AddItem(Loc.GetString(write ? "gizmo-block-key" : "gizmo-block-action"), 0);
                for (var i = 0; i < choices.Length; i++)
                {
                    var prefix = part.Role == GizmoPartRole.DoorControl ? "gizmo-door-" : "gizmo-action-";
                    menu.AddItem(write ? choices[i] : Loc.GetString(prefix + choices[i]), i + 1);
                }
                menu.OnItemSelected += args =>
                {
                    if (args.Id == 0)
                        return;
                    var value = choices[args.Id - 1];
                    block.B = write ? value : $"\"{value}\"";
                    field.Text = block.B;
                    menu.SelectId(0);
                    UpdatePreview();
                };
                row.AddChild(menu);
            }
        }
        row.AddChild(field);
        if (!write)
            return;

        var operand = Field(block.C, v => block.C = v, "gizmo-block-hint-operand", 100);
        if (part?.Role == GizmoPartRole.SpeechSynthesizer)
        {
            var presets = GizmoPartPrototype.VoicePresets.Keys.ToArray();
            var voices = new OptionButton { MinWidth = 110 };
            voices.AddItem(Loc.GetString("gizmo-voice-preset"), 0);
            for (var i = 0; i < presets.Length; i++)
                voices.AddItem(Loc.GetString("gizmo-voice-" + presets[i]), i + 1);
            voices.OnItemSelected += args =>
            {
                if (args.Id == 0)
                    return;
                field.Text = block.B = "voice";
                operand.Text = block.C = $"\"{presets[args.Id - 1]}\"";
                voices.SelectId(0);
                UpdatePreview();
            };
            row.AddChild(voices);
        }
        row.AddChild(operand);
    }

    private static GizmoPartRole[] EventRoles(string ev)
    {
        return ev switch
        {
            "press" => new[] { GizmoPartRole.Button },
            "sense" => new[] { GizmoPartRole.Sensor },
            "point" => new[] { GizmoPartRole.Pointer },
            "hear" => new[] { GizmoPartRole.Microphone, GizmoPartRole.Recorder },
            var e when Array.IndexOf(GizmoParser.DeviceEvents, e) >= 0 => GizmoPartPrototype.Readable,
            "signal" => new[] { GizmoPartRole.Radio, GizmoPartRole.StationRadio, GizmoPartRole.Wireless, GizmoPartRole.StationLink, GizmoPartRole.Peripheral },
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
        var speaker = Part(GizmoPartRole.Speaker, Part(GizmoPartRole.SpeechSynthesizer, "speaker1"));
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
