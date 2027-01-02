// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.Numerics;
using Content.Shared.DeadSpace.Gizmo;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Timing;
using Robust.Shared.Maths;
using Key = Robust.Client.Input.Keyboard.Key;

namespace Content.Client.DeadSpace.Gizmo.UI;

internal sealed class GizmoPilot : Control
{
    private static readonly Key[] Keys =
    [
        Key.W, Key.A, Key.S, Key.D, Key.Space, Key.E, Key.Q, Key.F, Key.Num1, Key.Num2, Key.Num3, Key.Num4,
    ];

    private GizmoCameraSystem? _cameras;
    private readonly IInputManager _input = IoCManager.Resolve<IInputManager>();
    private readonly Action<string>? _submit;
    private readonly VectorFont _font;
    private readonly bool _video;
    private bool _ready;
    private NetEntity? _camera;
    private int _held;
    private int _pressed;
    private int _angle = 90;
    private float _elapsed;
    private string _last = "";

    public GizmoPilot(Action<string>? submit, bool video, VectorFont font)
    {
        _submit = submit;
        _font = font;
        _video = video;
        MinSize = new Vector2(192, 230);
        HorizontalExpand = true;
        CanKeyboardFocus = KeyboardFocusOnClick = submit != null;
        MouseFilter = submit == null ? MouseFilterMode.Ignore : MouseFilterMode.Stop;
        OnKeyBindDown += ev =>
        {
            if (submit != null && _ready && ev.Function == EngineKeyFunctions.UIClick)
                GrabKeyboardFocus();
            if (HasKeyboardFocus())
                ev.Handle();
        };
        OnKeyBindUp += ev =>
        {
            if (HasKeyboardFocus())
                ev.Handle();
        };
    }

    public void Camera(string? id, bool ready)
    {
        _camera = NetEntity.TryParse(id ?? "", out var net) ? net : null;
        _ready = ready;
        CanKeyboardFocus = KeyboardFocusOnClick = _submit != null && ready;
        if (!ready && HasKeyboardFocus())
        {
            ReleaseKeyboardFocus();
            Stop();
        }
    }

    protected override void EnteredTree()
    {
        base.EnteredTree();
        if (_submit != null)
            _input.FirstChanceOnKeyEvent += Raw;
    }

    protected override void ExitedTree()
    {
        _input.FirstChanceOnKeyEvent -= Raw;
        Stop();
        base.ExitedTree();
    }

    private void Raw(KeyEventArgs ev, KeyEventType type)
    {
        if (!VisibleInTree || !HasKeyboardFocus())
            return;
        if (ev.Key == Key.Escape)
        {
            ev.Handle();
            ReleaseKeyboardFocus();
            Stop();
            return;
        }
        var index = Array.IndexOf(Keys, ev.Key);
        if (index < 0 || type != KeyEventType.Up && (ev.Control || ev.Alt || ev.System))
            return;
        if (type == KeyEventType.Up)
        {
            if ((_held & 1 << index) == 0)
                return;
            _held &= ~(1 << index);
        }
        else
        {
            _held |= 1 << index;
            if (type == KeyEventType.Down)
                _pressed |= 1 << index;
        }
        ev.Handle();
    }

    private void Stop()
    {
        _pressed = _held = 0;
        if (_last == "")
            return;
        _last = "";
        _submit?.Invoke("stop");
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (_submit == null)
            return;
        if (!HasKeyboardFocus() || !VisibleInTree || !IoCManager.Resolve<IClyde>().IsFocused)
        {
            Stop();
            return;
        }
        _elapsed += args.DeltaSeconds;
        if (_last != "" && _elapsed < 0.075f)
            return;
        var down = _held | _pressed;
        var point = UserInterfaceManager.MousePositionScaled.Position - GlobalPosition;
        if (HasPoint(point))
        {
            var delta = point - Size / 2;
            if (delta.LengthSquared() > 25)
                _angle = ((int) MathF.Round(MathF.Atan2(-delta.Y, delta.X) * 180f / MathF.PI) + 360) % 360;
            if (_input.IsKeyDown(Key.MouseLeft))
                down |= 1 << 12;
            if (_input.IsKeyDown(Key.MouseRight))
                down |= 1 << 13;
        }
        var state = down.ToString(CultureInfo.InvariantCulture) + "," + _angle.ToString(CultureInfo.InvariantCulture);
        if (state == _last && _elapsed < 0.22f)
            return;
        _pressed = 0;
        _elapsed = 0;
        _last = state;
        _submit(state);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        var center = PixelSize / 2;
        var radius = Math.Min(center.X, center.Y) - 2;
        var bounds = new UIBox2(0, 0, PixelSize.X, PixelSize.Y);
        handle.DrawRect(bounds, Color.FromHex("#09141b"));
        if (_video && _camera is { } id &&
            (_cameras ??= IoCManager.Resolve<IEntityManager>().System<GizmoCameraSystem>()).Image(id) is { } texture)
            handle.DrawTextureRect(texture, new UIBox2(center.X - radius, center.Y - radius, center.X + radius, center.Y + radius));
        else
        {
            var line = Color.FromHex("#122932");
            for (var x = center.X % 28; x < PixelSize.X; x += 28)
                handle.DrawLine(new Vector2(x, 0), new Vector2(x, PixelSize.Y), line);
            for (var y = center.Y % 28; y < PixelSize.Y; y += 28)
                handle.DrawLine(new Vector2(0, y), new Vector2(PixelSize.X, y), line);
            if (_video)
                handle.DrawString(_font, new Vector2(14, 14), Loc.GetString("gizmo-camera-off"), GizmoChrome.Gold);
        }
        if (_submit == null)
            return;
        var ink = !_ready ? GizmoChrome.Gold : HasKeyboardFocus() ? Color.Aquamarine : Color.SlateGray;
        var status = !_ready ? "gizmo-pilot-off" : HasKeyboardFocus() ? "gizmo-pilot-active" : "gizmo-pilot-idle";
        handle.DrawString(_font, new Vector2(14, PixelSize.Y - 32), Loc.GetString(status), ink);
        handle.DrawRect(bounds, ink, false);
        var origin = new Vector2(center.X, center.Y);
        handle.DrawCircle(origin, 6, ink, false);
        var angle = -_angle * MathF.PI / 180;
        handle.DrawLine(origin, origin + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 27, ink);
    }
}
