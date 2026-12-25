// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using System.Text;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Gizmo.Virus;

public abstract class GizmoVirusEffect : LayoutContainer
{
    protected static readonly Color Pink = Color.FromHex("#ff2fd2");
    protected static readonly Color Cyan = Color.FromHex("#2ff6ff");
    protected readonly Random Rng = new();
    protected float Time;

    public BaseWindow Target = default!;

    protected GizmoVirusEffect()
    {
        MouseFilter = MouseFilterMode.Ignore;
    }

    public void Track()
    {
        LayoutContainer.SetPosition(this, Target.GlobalPosition);
        SetSize = Target.Size;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        Time += args.DeltaSeconds;
        Tick(args.DeltaSeconds);
    }

    protected abstract void Tick(float dt);

    public abstract void Restore();

    protected IEnumerable<Control> Leaves()
    {
        var stack = new Stack<Control>();
        stack.Push(Target);
        while (stack.Count > 0)
        {
            var control = stack.Pop();
            if (!control.Visible)
                continue;
            if (control is Label or Button or RichTextLabel or TextureRect && control != Target)
            {
                if (control.PixelSize.X > 6 && control.PixelSize.Y > 6)
                    yield return control;
                if (control is not Button)
                    continue;
            }

            foreach (var child in control.Children)
                stack.Push(child);
        }
    }

    protected Vector2 Local(Control control)
    {
        return control.GlobalPixelPosition - GlobalPixelPosition + control.PixelSize / 2f;
    }

    protected static void Thick(DrawingHandleScreen handle, Vector2 a, Vector2 b, float width, Color color)
    {
        var d = b - a;
        var length = d.Length();
        if (length < 0.01f)
            return;
        var n = new Vector2(-d.Y, d.X) / length * (width / 2f);
        var verts = new List<Vector2> { a + n, b + n, b - n, a + n, b - n, a - n };
        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, verts, color);
    }
}

public sealed class GizmoSpiderEffect : GizmoVirusEffect
{
    private sealed class Grab
    {
        public Control Target = default!;
        public Thickness Margin;
        public Color? Modulate;
        public Font? Font;
        public Color? FontColor;
        public Color Tint;
    }

    private readonly List<Grab> _grabs = new();
    private readonly Control _body;
    private readonly Font[] _fonts;
    private Vector2 _pos = new(60, 60);
    private Vector2 _vel;
    private Control? _target;
    private float _nextPick = 1f;

    public GizmoSpiderEffect()
    {
        var cache = IoCManager.Resolve<IResourceCache>();
        var font = cache.GetResource<FontResource>("/EngineFonts/NotoSans/NotoSans-Regular.ttf");
        _fonts = new Font[] { new VectorFont(font, 18), new VectorFont(font, 24), new VectorFont(font, 32) };
        _body = new Control { MouseFilter = MouseFilterMode.Stop, SetSize = new Vector2(46, 46) };
        AddChild(_body);
    }

    protected override void Tick(float dt)
    {
        if (PixelSize.X < 40)
            return;

        _nextPick -= dt;
        if (_target == null && _nextPick <= 0)
        {
            var taken = _grabs.Select(g => g.Target).ToHashSet();
            var options = Leaves().Where(c => !taken.Contains(c)).ToList();
            _target = options.Count > 0 ? options[Rng.Next(options.Count)] : null;
            _nextPick = 1.6f + (float) Rng.NextDouble() * 1.4f;
        }

        var goal = _target != null && _target.VisibleInTree
            ? Local(_target)
            : new Vector2(PixelSize.X * (0.5f + 0.35f * MathF.Sin(Time * 0.4f)), PixelSize.Y * (0.5f + 0.3f * MathF.Cos(Time * 0.53f)));
        var toGoal = goal - _pos;
        _vel += toGoal * dt * 3.5f + new Vector2((float) Rng.NextDouble() - 0.5f, (float) Rng.NextDouble() - 0.5f) * 140f * dt;
        _vel *= MathF.Pow(0.08f, dt);
        _pos += _vel * dt;
        _pos = Vector2.Clamp(_pos, new Vector2(10), PixelSize - new Vector2(10));

        if (_target != null && toGoal.Length() < 24f)
        {
            Take(_target);
            _target = null;
        }

        LayoutContainer.SetPosition(_body, _pos / UIScale - new Vector2(23));
    }

    private void Take(Control target)
    {
        var grab = new Grab
        {
            Target = target,
            Margin = target.Margin,
            Modulate = target.ModulateSelfOverride,
            Tint = Rng.Next(2) == 0 ? Pink : Cyan,
        };

        var shift = new Vector2(Rng.Next(-70, 71), Rng.Next(-36, 37));
        target.Margin = new Thickness(target.Margin.Left + shift.X, target.Margin.Top + shift.Y,
            target.Margin.Right - shift.X, target.Margin.Bottom - shift.Y);
        target.ModulateSelfOverride = grab.Tint;
        if (target is Label label)
        {
            grab.Font = label.FontOverride;
            grab.FontColor = label.FontColorOverride;
            label.FontOverride = _fonts[Rng.Next(_fonts.Length)];
            label.FontColorOverride = grab.Tint;
        }

        _grabs.Add(grab);
        if (_grabs.Count > 9)
        {
            Release(_grabs[0]);
            _grabs.RemoveAt(0);
        }
    }

    private static void Release(Grab grab)
    {
        grab.Target.Margin = grab.Margin;
        grab.Target.ModulateSelfOverride = grab.Modulate;
        if (grab.Target is Label label)
        {
            label.FontOverride = grab.Font;
            label.FontColorOverride = grab.FontColor;
        }
    }

    public override void Restore()
    {
        foreach (var grab in _grabs)
            Release(grab);
        _grabs.Clear();
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);
        foreach (var grab in _grabs)
        {
            if (!grab.Target.VisibleInTree)
                continue;
            var center = Local(grab.Target);
            var half = grab.Target.PixelSize / 2f;
            handle.DrawRect(new UIBox2(center - half - new Vector2(2), center + half + new Vector2(2)), grab.Tint, false);
            handle.DrawLine(_pos, center, grab.Tint.WithAlpha(0.6f));
        }

        var heading = _vel.LengthSquared() > 1f ? MathF.Atan2(_vel.Y, _vel.X) : Time;
        for (var i = 0; i < 8; i++)
        {
            var side = i < 4 ? 1f : -1f;
            var k = i % 4;
            var baseAngle = heading + side * (0.6f + k * 0.55f);
            var gait = MathF.Sin(Time * 9f + i * 1.7f) * 0.25f;
            var knee = _pos + new Vector2(MathF.Cos(baseAngle + gait), MathF.Sin(baseAngle + gait)) * 30f;
            var footAngle = baseAngle + side * 0.5f - gait;
            var foot = knee + new Vector2(MathF.Cos(footAngle), MathF.Sin(footAngle)) * 34f;
            handle.DrawLine(_pos, knee, Cyan);
            handle.DrawLine(knee, foot, Cyan);
            handle.DrawCircle(knee, 3f, Pink);
            handle.DrawCircle(foot, 2.5f, Pink);
        }

        var forward = new Vector2(MathF.Cos(heading), MathF.Sin(heading));
        Thick(handle, _pos - forward * 14f, _pos + forward * 14f, 12f, Color.FromHex("#1d2a6b"));
        Thick(handle, _pos - forward * 10f, _pos + forward * 10f, 6f, Cyan.WithAlpha(0.8f));
        handle.DrawCircle(_pos + forward * 15f, 4f, Color.FromHex("#ffd23c"));
    }
}

public sealed class GizmoGlitchEffect : GizmoVirusEffect
{
    private readonly Dictionary<Container, List<Control>> _orders = new();
    private readonly Dictionary<Button, string?> _texts = new();
    private readonly List<(UIBox2 Box, Color Color)> _bars = new();
    private float _nextBars;
    private float _nextSwap = 1.2f;
    private float _nextScramble = 0.8f;
    private const string Junk = "#$%&@!?01ЖЩЫЪ▓▒░█<>/\\";

    protected override void Tick(float dt)
    {
        _nextBars -= dt;
        if (_nextBars <= 0)
        {
            _nextBars = 0.06f + (float) Rng.NextDouble() * 0.08f;
            _bars.Clear();
            var count = Rng.Next(2, 7);
            for (var i = 0; i < count; i++)
            {
                var y = (float) Rng.NextDouble() * PixelSize.Y;
                var h = 2f + (float) Rng.NextDouble() * 14f;
                var x = (float) Rng.NextDouble() * PixelSize.X * 0.6f;
                var w = PixelSize.X * (0.2f + (float) Rng.NextDouble() * 0.8f);
                var color = Rng.Next(3) switch
                {
                    0 => Pink,
                    1 => Cyan,
                    _ => Color.FromHex("#000000"),
                };
                _bars.Add((new UIBox2(x, y, x + w, y + h), color.WithAlpha(0.18f + (float) Rng.NextDouble() * 0.3f)));
            }
        }

        _nextSwap -= dt;
        if (_nextSwap <= 0)
        {
            _nextSwap = 1.1f + (float) Rng.NextDouble() * 1.2f;
            Swap();
        }

        _nextScramble -= dt;
        if (_nextScramble <= 0)
        {
            _nextScramble = 0.5f + (float) Rng.NextDouble() * 0.7f;
            Scramble();
        }
    }

    private void Swap()
    {
        var containers = new List<Container>();
        var stack = new Stack<Control>();
        stack.Push(Target);
        while (stack.Count > 0)
        {
            var control = stack.Pop();
            if (control is BoxContainer or GridContainer && control.Children.Count(c => c is Button && c.Visible) >= 2)
                containers.Add((Container) control);
            foreach (var child in control.Children)
                stack.Push(child);
        }

        if (containers.Count == 0)
            return;

        var container = containers[Rng.Next(containers.Count)];
        if (!_orders.ContainsKey(container))
            _orders[container] = container.Children.ToList();

        var buttons = container.Children.Where(c => c is Button && c.Visible).ToList();
        var a = buttons[Rng.Next(buttons.Count)];
        var b = buttons[Rng.Next(buttons.Count)];
        if (a == b)
            return;
        var ia = a.GetPositionInParent();
        var ib = b.GetPositionInParent();
        a.SetPositionInParent(ib);
        b.SetPositionInParent(ia);
    }

    private void Scramble()
    {
        foreach (var (button, text) in _texts)
        {
            if (Rng.NextDouble() < 0.7)
                button.Text = text;
        }

        _texts.Clear();
        var buttons = Leaves().OfType<Button>().Where(b => !string.IsNullOrEmpty(b.Text)).ToList();
        for (var i = 0; i < Math.Min(3, buttons.Count); i++)
        {
            var button = buttons[Rng.Next(buttons.Count)];
            if (_texts.ContainsKey(button))
                continue;
            _texts[button] = button.Text;
            var builder = new StringBuilder(button.Text);
            for (var c = 0; c < builder.Length; c++)
            {
                if (Rng.NextDouble() < 0.45)
                    builder[c] = Junk[Rng.Next(Junk.Length)];
            }

            button.Text = builder.ToString();
        }
    }

    public override void Restore()
    {
        foreach (var (button, text) in _texts)
            button.Text = text;
        _texts.Clear();

        foreach (var (container, order) in _orders)
        {
            for (var i = 0; i < order.Count; i++)
            {
                if (order[i].Parent == container)
                    order[i].SetPositionInParent(i);
            }
        }

        _orders.Clear();
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);
        for (var y = 0f; y < PixelSize.Y; y += 3f)
            handle.DrawRect(new UIBox2(0, y, PixelSize.X, y + 1f), Color.Black.WithAlpha(0.08f));

        foreach (var (box, color) in _bars)
        {
            handle.DrawRect(box, color);
            handle.DrawRect(box.Translated(new Vector2(4, 0)), Pink.WithAlpha(color.A * 0.4f));
            handle.DrawRect(box.Translated(new Vector2(-4, 0)), Cyan.WithAlpha(color.A * 0.4f));
        }

        if (MathF.Sin(Time * 3.1f) > 0.93f)
            handle.DrawRect(new UIBox2(Vector2.Zero, PixelSize), Pink.WithAlpha(0.12f));
    }
}

public sealed class GizmoAdwareEffect : GizmoVirusEffect
{
    private readonly List<Control> _popups = new();
    private float _next = 1.5f;
    private const int MaxPopups = 7;
    private const int Lines = 6;

    protected override void Tick(float dt)
    {
        _next -= dt;
        if (_next > 0 || _popups.Count >= MaxPopups || PixelSize.X < 200)
            return;

        _next = 2.8f + (float) Rng.NextDouble() * 2f;
        Spawn(_popups.Count == 0);
    }

    private void Spawn(bool ransom)
    {
        var index = Rng.Next(1, Lines + 1);
        var titleColor = ransom ? Color.FromHex("#b30000") : Rng.Next(2) == 0 ? Color.FromHex("#ffd23c") : Pink;
        var panel = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat
            {
                BackgroundColor = Color.FromHex("#f2f2f2"),
                BorderColor = titleColor,
                BorderThickness = new Thickness(2),
            },
            MouseFilter = MouseFilterMode.Stop,
            MinSize = ransom ? new Vector2(320, 150) : new Vector2(220, 100),
        };

        var box = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
        var bar = new PanelContainer { PanelOverride = new StyleBoxFlat(titleColor) };
        var barRow = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal };
        barRow.AddChild(new Label
        {
            Text = Loc.GetString(ransom ? "gizmo-adware-ransom-title" : $"gizmo-adware-title-{index}"),
            FontColorOverride = ransom ? Color.White : Color.Black,
            HorizontalExpand = true,
            Margin = new Thickness(4, 0),
        });
        var close = new Button { Text = "✕", MinWidth = 24 };
        barRow.AddChild(close);
        bar.AddChild(barRow);
        box.AddChild(bar);
        box.AddChild(new Label
        {
            Text = Loc.GetString(ransom ? "gizmo-adware-ransom-text" : $"gizmo-adware-text-{index}"),
            FontColorOverride = Color.Black,
            Margin = new Thickness(6),
        });
        panel.AddChild(box);

        close.OnPressed += _ =>
        {
            if (!ransom && Rng.NextDouble() < 0.25)
            {
                LayoutContainer.SetPosition(panel, RandomSpot(panel));
                return;
            }

            panel.Orphan();
            _popups.Remove(panel);
            if (!ransom && Rng.NextDouble() < 0.35 && _popups.Count < MaxPopups - 1)
            {
                Spawn(false);
                Spawn(false);
            }
        };

        AddChild(panel);
        LayoutContainer.SetPosition(panel, RandomSpot(panel));
        _popups.Add(panel);
    }

    private Vector2 RandomSpot(Control panel)
    {
        var size = panel.MinSize;
        var max = Size - size - new Vector2(10, 10);
        return new Vector2(10 + (float) Rng.NextDouble() * MathF.Max(1, max.X - 10), 30 + (float) Rng.NextDouble() * MathF.Max(1, max.Y - 30));
    }

    public override void Restore()
    {
        foreach (var popup in _popups)
            popup.Orphan();
        _popups.Clear();
    }
}
