// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed class SolderGaugeControl : Control
{
    private readonly Font _font;
    private readonly Random _random = new();
    private float _phase;
    private float _speed = 1.05f;
    private float _center = 0.5f;
    private float _width = 0.2f;
    private float _flash;
    private string _verdict = "";
    private Color _verdictColor = Color.White;

    public bool Active;

    public event Action<float>? Struck;

    public float Value => 0.5f + 0.5f * MathF.Sin(_phase);

    public SolderGaugeControl()
    {
        var cache = IoCManager.Resolve<IResourceCache>();
        _font = new VectorFont(cache.GetResource<FontResource>("/EngineFonts/NotoSans/NotoSans-Regular.ttf"), 12);
        MouseFilter = MouseFilterMode.Stop;
        MinSize = new Vector2(120, 260);
        VerticalExpand = true;
    }

    public void NextJoint(int index)
    {
        _speed = 1.05f + index * 0.05f + (float) _random.NextDouble() * 0.2f;
        _center = 0.32f + (float) _random.NextDouble() * 0.36f;
        _width = MathF.Max(0.11f, 0.2f - index * 0.005f);
    }

    public float Strike()
    {
        var distance = MathF.Abs(Value - _center);
        var quality = Math.Clamp(1f - MathF.Max(0f, distance - _width * 0.25f) / _width, 0.02f, 1f);
        _flash = 1f;
        if (quality >= 0.85f)
        {
            _verdict = Loc.GetString("gizmo-solder-perfect");
            _verdictColor = Color.FromHex("#7dff8a");
        }
        else if (quality >= 0.6f)
        {
            _verdict = Loc.GetString("gizmo-solder-good");
            _verdictColor = Color.FromHex("#d8ff7d");
        }
        else
        {
            _verdict = Loc.GetString(Value < _center ? "gizmo-solder-cold" : "gizmo-solder-hot");
            _verdictColor = Color.FromHex("#ff7d7d");
        }

        Struck?.Invoke(quality);
        return quality;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (!Active || args.Function != EngineKeyFunctions.UIClick)
            return;
        args.Handle();
        Strike();
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (Active)
            _phase += args.DeltaSeconds * _speed * 1.35f;
        _flash = MathF.Max(0f, _flash - args.DeltaSeconds * 1.5f);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);
        var size = PixelSize;
        var tube = new UIBox2(size.X * 0.35f, 24f, size.X * 0.65f, size.Y - 48f);
        handle.DrawRect(new UIBox2(tube.TopLeft - new Vector2(3), tube.BottomRight + new Vector2(3)), Color.FromHex("#1b1f24"));

        for (var y = tube.Top; y < tube.Bottom; y += 2f)
        {
            var t = 1f - (y - tube.Top) / tube.Height;
            var color = new Color(0.2f + t * 0.8f, 0.25f + (1f - MathF.Abs(t - 0.5f) * 2f) * 0.4f, 1f - t, 1f);
            handle.DrawRect(new UIBox2(tube.Left, y, tube.Right, y + 2f), color.WithAlpha(0.25f));
        }

        var zoneTop = tube.Bottom - (_center + _width / 2f) * tube.Height;
        var zoneBottom = tube.Bottom - (_center - _width / 2f) * tube.Height;
        handle.DrawRect(new UIBox2(tube.Left - 6, zoneTop, tube.Right + 6, zoneBottom), Color.FromHex("#3cff6a").WithAlpha(0.45f));
        handle.DrawRect(new UIBox2(tube.Left - 6, zoneTop, tube.Right + 6, zoneBottom), Color.FromHex("#3cff6a"), false);

        var needle = tube.Bottom - Value * tube.Height;
        handle.DrawRect(new UIBox2(tube.Left - 12, needle - 2, tube.Right + 12, needle + 2), Active ? Color.White : Color.Gray);

        var degrees = (int) (180 + Value * 260);
        handle.DrawString(_font, new Vector2(4, 2), $"{degrees}°C", Color.White);

        if (_flash > 0 && _verdict.Length > 0)
            handle.DrawString(_font, new Vector2(4, size.Y - 40), _verdict, _verdictColor.WithAlpha(MathF.Min(1f, _flash * 2f)));
    }
}
