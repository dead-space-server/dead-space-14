// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Client.Pinpointer.UI;
using Content.Shared.DeadSpace.Gizmo;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Confirm = Content.Client.UserInterface.Controls.ConfirmButton;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed partial class GizmoWidgetPane
{
    internal EntityUid? Device;
    private readonly List<Action<float>> _animations = new();
    private readonly Dictionary<Control, GizmoWidget> _drops = new();
    private string? _drag;
    private float _elapsed;
    private PromptWindow? _prompt;

    private sealed class PromptWindow : GizmoLabWindow
    {
        public void SetContent(Control content) => Contents.AddChild(content);
    }

    private void CloseDialog()
    {
        var old = _prompt;
        _prompt = null;
        old?.Close();
    }

    protected override void ExitedTree()
    {
        CloseDialog();
        base.ExitedTree();
    }

    private void ShowDialog(GizmoWidget widget, GizmoPanelView view)
    {
        if (_prompt != null || view.Locked)
            return;
        var window = new PromptWindow { Title = widget.Caption, MinSize = new Vector2(310, 150) };
        _prompt = window;
        var body = Column(6);
        window.SetContent(body);
        void Answer(string value)
        {
            if (_prompt != window)
                return;
            CloseDialog();
            Send?.Invoke(new GizmoPanelInput(widget.Id, value, view.Revision));
        }
        void Choice(string label, Action selected)
        {
            var key = new Button { Text = label, HorizontalExpand = true };
            key.OnPressed += _ => selected();
            body.AddChild(key);
        }
        if (widget.Choices.Length == 0)
        {
            var field = new LineEdit
            {
                HorizontalExpand = true,
                IsValid = text => text.Length <= 80 && GizmoLayout.PlainText(text),
                PlaceHolder = widget.Tip,
            };
            field.OnTextEntered += e => Answer(e.Text);
            body.AddChild(field);
            Choice(Loc.GetString("gizmo-dialog-ok"), () => Answer(field.Text));
        }
        else
            foreach (var choice in widget.Choices)
                Choice(choice, () => Answer(choice));
        Choice(Loc.GetString("gizmo-dialog-cancel"), () => window.Close());
        window.OnClose += () =>
        {
            if (_prompt != window)
                return;
            _prompt = null;
            Send?.Invoke(new GizmoPanelInput(widget.Id, "", view.Revision, true));
        };
        window.OpenCentered();
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        _elapsed += args.DeltaSeconds;
        foreach (var animate in _animations)
            animate(args.DeltaSeconds);
    }

    private void Decorate(Control item, GizmoWidget widget)
    {
        if (widget.Tip.Length > 0)
        {
            item.ToolTip = widget.Tip;
            if (item.MouseFilter == MouseFilterMode.Ignore)
                item.MouseFilter = MouseFilterMode.Pass;
        }
        if (widget.Effect == "blink")
            _animations.Add(_ => item.Modulate = Color.White.WithAlpha(0.7f + MathF.Sin(_elapsed * 5) * 0.3f));
        if (widget.Effect == "fade")
        {
            var alpha = 0f;
            _animations.Add(dt =>
            {
                alpha = item.VisibleInTree ? Math.Min(alpha + dt * 3, 1f) : 0f;
                item.Modulate = Color.White.WithAlpha(alpha);
            });
        }
    }

    private static Confirm ConfirmKey(GizmoWidget widget, bool locked)
    {
        return new Confirm
        {
            Disabled = locked, Text = widget.Caption, ConfirmationText = widget.Confirm,
            HorizontalExpand = true,
        };
    }

    private void Visual(Control parent, GizmoWidget widget)
    {
        if (widget.Kind == "sprite" && !widget.Source.StartsWith("gizmo_", StringComparison.Ordinal))
        {
            var prototypes = IoCManager.Resolve<IPrototypeManager>();
            if (prototypes.TryIndex<EntityPrototype>(widget.Source, out var prototype) &&
                !prototype.Abstract && prototype.Components.ContainsKey("Sprite"))
            {
                var texture = PreviewIcon is { } preview && preview.Source == widget.Source
                    ? preview.Icon
                    : IoCManager.Resolve<IEntitySystemManager>().GetEntitySystem<Robust.Client.GameObjects.SpriteSystem>()
                        .GetPrototypeIcon(widget.Source).Default;
                if (Skin != null)
                {
                    parent.AddChild(new GizmoPanelIllustration(Skin, texture, widget.Height));
                    return;
                }
                parent.AddChild(new TextureRect
                {
                    Texture = texture,
                    MinSize = new Vector2(48, 48),
                    Stretch = TextureRect.StretchMode.KeepAspectCentered,
                });
            }
            return;
        }
        var manager = IoCManager.Resolve<IEntityManager>();
        var port = widget.Kind == "portrait";
        var sprite = new SpriteView
        {
            MinSize = new Vector2(port ? 96 : 44),
            Scale = port ? new Vector2(2.5f) : Vector2.One,
            OverrideDirection = Direction.South,
            SpriteOffset = true,
        };
        parent.AddChild(sprite);
        _refresh.Add(data =>
        {
            var id = data.GetValueOrDefault("$" + widget.Source);
            var uid = NetEntity.TryParse(id, out var net) ? manager.GetEntity(net) : EntityUid.Invalid;
            sprite.SetEntity(manager.EntityExists(uid) ? uid : null);
        });
    }

    private void Palette(Control parent, GizmoWidget widget, GizmoPanelView view, Action<string> submit)
    {
        var box = Column(4);
        var colors = new BoxContainer { HorizontalExpand = true };
        var line = new BoxContainer { HorizontalExpand = true };
        var preview = new PanelContainer { MinSize = new Vector2(34, 30) };
        var value = new LineEdit { Text = "#80E6C9", HorizontalExpand = true, Editable = !view.Locked,
            IsValid = s => s.Length <= 7 };
        var apply = new Button { Text = Loc.GetString("gizmo-ui-apply"), Disabled = view.Locked };
        var undo = new Button { Text = Loc.GetString("gizmo-ui-reset") };
        var last = value.Text;
        void Paint(string text)
        {
            var valid = GizmoLayout.Hex(text);
            apply.Disabled = view.Locked || !valid;
            if (valid)
                preview.PanelOverride = new Robust.Client.Graphics.StyleBoxFlat(Color.FromHex(text));
        }
        void Pick(string text)
        {
            value.Text = text;
            Paint(text);
        }
        foreach (var hex in new[] { "#F27575", "#FFA348", "#FFE05B", "#65D78B", "#80E6C9", "#6BB5FF", "#AA91E8", "#FE89C8", "#FFFFFF", "#1D2D38" })
        {
            var button = new Button { Text = "●", Modulate = Color.FromHex(hex), ToolTip = hex,
                HorizontalExpand = true, Disabled = view.Locked };
            button.OnPressed += _ => Pick(hex);
            colors.AddChild(button);
        }
        void Save()
        {
            if (view.Locked || !GizmoLayout.Hex(value.Text))
                return;
            last = value.Text.ToUpperInvariant();
            submit(last);
        }
        value.OnTextChanged += e => Paint(e.Text);
        value.OnTextEntered += _ => Save();
        apply.OnPressed += _ => Save();
        undo.OnPressed += _ => Pick(last);
        line.AddChild(preview);
        line.AddChild(value);
        line.AddChild(undo);
        line.AddChild(apply);
        box.AddChild(colors);
        box.AddChild(line);
        parent.AddChild(box);
        Paint(last);
        string? previous = null;
        _refresh.Add(data =>
        {
            if (!data.TryGetValue(widget.Binding, out var raw) || !GizmoLayout.Hex(raw) || previous == raw)
                return;
            previous = last = raw;
            Pick(raw);
        });
    }

    private void Transfer(Control parent, GizmoWidget widget, GizmoPanelView view)
    {
        var button = new Button { Text = widget.Caption, Disabled = view.Locked, HorizontalExpand = true };
        parent.AddChild(button);
        if (widget.Kind == "drop")
        {
            _drops.Add(button, widget);
            return;
        }
        button.OnKeyBindDown += e =>
        {
            if (view.Locked || e.Function != EngineKeyFunctions.UIClick)
                return;
            _drag = widget.Id;
            foreach (var (target, to) in _drops)
                if (to.Choices.Contains(_drag))
                    target.Modulate = GizmoChrome.Mint;
        };
        button.OnKeyBindUp += e =>
        {
            if (e.Function != EngineKeyFunctions.UIClick || _drag != widget.Id)
                return;
            _drag = null;
            foreach (var (target, to) in _drops)
            {
                target.Modulate = Color.White;
                if (target.VisibleInTree && target.GlobalPixelRect.Contains((Vector2i) e.PointerLocation.Position) &&
                    to.Choices.Contains(widget.Id))
                    Send?.Invoke(new GizmoPanelInput(to.Id, widget.Id, view.Revision));
            }
        };
    }
}

internal sealed partial class GizmoStationMap : NavMapControl
{
    public Action<string>? Pick;
    private string _markers = "";
    private Vector2? _selected;

    public void Mark(string value)
    {
        if (value == _markers)
            return;
        _markers = value;
        RefreshMarks();
    }

    private void RefreshMarks()
    {
        TrackedCoordinates.Clear();
        if (MapUid is not { } grid)
            return;
        foreach (var part in _markers.Split('|').Take(12))
        {
            var fields = part.Split(',');
            if (fields.Length == 2 && int.TryParse(fields[0], out var x) && int.TryParse(fields[1], out var y) &&
                x is >= -2048 and <= 2048 && y is >= -2048 and <= 2048)
                TrackedCoordinates[new EntityCoordinates(grid, x + 0.5f, y + 0.5f)] = (true, GizmoChrome.Mint);
        }
        if (_selected is { } pos)
            TrackedCoordinates[new EntityCoordinates(grid, pos)] = (true, GizmoChrome.Gold);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        if (EntManager.TryGetComponent<TransformComponent>(Owner, out var device) && MapUid != device.GridUid)
        {
            MapUid = device.GridUid;
            _selected = null;
            ForceNavMapUpdate();
            RefreshMarks();
        }
        base.FrameUpdate(args);
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);
        if (args.Function != EngineKeyFunctions.UIClick || Pick == null || MinimapScale <= 0 ||
            Vector2.Distance(StartDragPosition, args.PointerLocation.Position) > 6 ||
            !EntManager.TryGetComponent<PhysicsComponent>(MapUid, out var physics))
            return;
        var point = (args.PointerLocation.Position - GlobalPixelPosition - MidPointVector) / MinimapScale;
        var pos = Offset + physics.LocalCenter + new Vector2(point.X, -point.Y);
        var x = (int) MathF.Floor(pos.X);
        var y = (int) MathF.Floor(pos.Y);
        if (x is < -2048 or > 2048 || y is < -2048 or > 2048)
            return;
        _selected = new Vector2(x + 0.5f, y + 0.5f);
        RefreshMarks();
        Pick(x.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + y.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
}
