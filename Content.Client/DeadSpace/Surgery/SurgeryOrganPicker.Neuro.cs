// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Body.Neurology;
using Content.Shared.DeadSpace.Surgery;
using Robust.Client.Graphics;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;

namespace Content.Client.DeadSpace.Surgery;

public sealed partial class SurgeryOrganPicker
{
    private static readonly Vector2 VesselInset = new(55, 95);
    private NeuroTool? _mode;
    private EntityUid? _instrument;
    private SurgeryStage _stage;
    private NeuroStroke? _stroke;
    private Vector2 _origin;
    internal event Action<BrainPoint, NeuroMotion, Vector2>? Motion;

    internal Vector2? VesselPoint(Vector2 screen) => Local(screen) - VesselInset;

    internal void SetInstrument(EntityUid? tool, NeuroTool? mode, SurgeryStage stage)
    {
        if (_instrument == tool && _mode == mode && _stage == stage)
            return;
        _instrument = tool;
        _mode = mode;
        _stage = stage;
        _stroke = null;
        _joint = null;
    }

    private void BeginStroke(NeuroTool mode, BrainPoint point, Vector2 origin)
    {
        _origin = origin;
        _elapsed = 0;
        _stroke = new NeuroStroke(mode, point);
        Motion?.Invoke(point, NeuroMotion.Start, Vector2.Zero);
    }

    private void MoveStroke(Vector2 position)
    {
        if (_stroke is not { } stroke)
            return;
        var offset = position - _origin;
        if (stroke.Pass(offset))
            Motion?.Invoke(stroke.Point, NeuroMotion.Pass, offset);
        else if (!stroke.OnPath(offset))
            ReleaseStroke(position);
    }

    private void ReleaseStroke(Vector2 position)
    {
        if (_stroke is not { } stroke)
            return;
        _stroke = null;
        Motion?.Invoke(stroke.Point, NeuroMotion.Release, position - _origin);
    }

    private void DrawStroke(DrawingHandleScreen handle, NeuroStroke stroke)
    {
        var active = Color.FromHex("#FFCC71");
        var done = Color.FromHex("#75EDC9");
        var border = Color.FromHex("#151D29");
        void Box(Vector2 at, float radius, Color color) =>
            handle.DrawRect(new UIBox2(at - new Vector2(radius), at + new Vector2(radius)), color);
        var center = Vector2.Round(_origin);
        if (stroke.Steps > 0)
        {
            var from = center;
            for (var n = 1; n <= stroke.Steps; n++)
            {
                var to = center + stroke.Target(n);
                var ink = stroke.Passed >= n ? done : stroke.Passed + 1 == n ? active : Color.LightGray;
                for (var k = 1; k < 5; k++)
                {
                    var dot = Vector2.Round(Vector2.Lerp(from, to, k * 0.2f));
                    Box(dot, 2, border);
                    Box(dot, 1, ink);
                }
                from = to;
            }
            for (var n = 0; n <= stroke.Steps; n++)
            {
                var at = n == 0 ? center : center + stroke.Target(n);
                var next = n == stroke.Passed + 1;
                Box(at, next ? 9 : 6, border);
                Box(at, next ? 7 : 4, n <= stroke.Passed ? done : next ? active : Color.LightGray);
                if (n > stroke.Passed)
                    Box(at, next ? 4 : 2, border);
            }
            var prompt = Loc.GetString(stroke.Passed == stroke.Steps ? "neuro-release" : "neuro-trace");
            handle.DrawString(_readout, new Vector2(16, Height - 27), prompt, Color.White);
            for (var n = 0; n < stroke.Steps; n++)
                Box(new Vector2(Width - 78 + n * 18, Height - 17), 6, n < stroke.Passed ? done : border);
            return;
        }

        var (min, max) = stroke.Window;
        var inkColor = _elapsed < min ? active : _elapsed <= max ? done : Color.Salmon;
        var start = center + new Vector2(-52, center.Y > 106 ? -38 : 32);
        var rate = 104 / (max + 0.25f);
        handle.DrawRect(new UIBox2(start - new Vector2(3), start + new Vector2(107, 13)), border);
        handle.DrawRect(new UIBox2(start, start + new Vector2(104, 10)), Color.FromHex("#883F51"));
        handle.DrawRect(new UIBox2(start + new Vector2(min * rate, 0), start + new Vector2(max * rate, 10)), Color.FromHex("#309771"));
        var x = start.X + MathF.Round(Math.Min(104, _elapsed * rate));
        handle.DrawRect(new UIBox2(x - 2, start.Y - 3, x + 2, start.Y + 13), Color.White);
        for (var xSide = -10; xSide <= 10; xSide += 20)
        for (var ySide = -10; ySide <= 10; ySide += 20)
            Box(center + new Vector2(xSide, ySide), 2, inkColor);
        var text = Loc.GetString(_elapsed >= min && _elapsed <= max ? "neuro-release" : "neuro-hold");
        handle.DrawString(_readout, new Vector2(16, Height - 27), text, inkColor);
    }
}
