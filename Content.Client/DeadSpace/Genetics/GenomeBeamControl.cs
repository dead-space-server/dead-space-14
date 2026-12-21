// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Genetics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Timing;
using static Content.Client.DeadSpace.Genetics.GenomeConsoleSkin;

namespace Content.Client.DeadSpace.Genetics;

public sealed class GenomeBeamControl : GenomePixelDisplay
{
    private const int ContactCount = 8;
    private const float RailInset = 19f;
    private const float StopHalfWidth = 7f;
    private const float GripOffset = 48f;
    private const float GripHalfWidth = 12f;
    private const float ShotDuration = 0.43f;
    private const float ImpactTime = 1f / 1.65f;
    private const float ScatterFlight = 0.58f;
    private const float ScatterHold = 0.32f;
    private const float ContactHold = 0.56f;
    private const float DeployDuration = 0.94f;
    private const float RailStage = 0.58f;
    private static readonly Color RailHighlight = Color.FromHex("#9BA7AA");
    private static readonly Color Chamber = Color.FromHex("#1B2235");
    private static readonly Color ScatterHead = Color.FromHex("#FFC29A");
    internal int Digit;
    internal int Strength = 1;
    internal GeneticsBeamMode Focus = GeneticsBeamMode.Focused;
    internal int Heat;
    internal bool Resonance;
    internal bool Writing;
    private readonly GenomeConsoleSkin _skin = new();
    private int _segment = -1;
    private bool _revealing;
    private float _reveal;
    private int _changedContacts;
    private int _scatterContacts;
    private float _resultAge;
    private Color _resultColor;
    private float _emission;
    private int _emissionDigit;
    private int _hitDigit;
    private bool _shotQueued;
    private float _aimDuration;
    private float _aimProgress;
    private float _travelFrom = 0.5f;
    private float _travelTo = 0.5f;
    private float _travelProgress = 1f;

    private bool Online => _segment >= 0;
    private float BeamIntensity => Online && Digit == _emissionDigit ? _emission * _emission : 0f;
    private float FeedbackEnd => _scatterContacts != 0 ? ScatterFlight + ScatterHold : ContactHold;

    internal event Action<int, Color>? ContactsReached;

    private float CarriagePosition
    {
        get
        {
            var eased = _travelProgress * _travelProgress * (3f - 2f * _travelProgress);
            return _travelFrom + (_travelTo - _travelFrom) * eased;
        }
    }

    public GenomeBeamControl()
    {
        MouseFilter = MouseFilterMode.Ignore;
        RectClipContent = true;
    }

    internal int Segment => _segment;

    internal void SetSegment(int address, bool animate)
    {
        if (_segment == address)
            return;

        _segment = address;
        _reveal = animate ? 0f : 1f;
        _revealing = false;
        _emission = 0f;
        _shotQueued = false;
    }

    internal void FinishReveal() => _reveal = 1f;

    internal void Reveal()
    {
        _revealing = true;
    }

    internal void StartAim(float duration)
    {
        _aimDuration = duration;
        _aimProgress = 0f;
        _emission = 0f;
        _shotQueued = false;
    }

    internal void StopAim() => _aimDuration = 0f;

    internal void ClearResult()
    {
        _changedContacts = 0;
        _scatterContacts = 0;
    }

    internal void Emit(int hit, int contacts, Color color)
    {
        _emissionDigit = Digit;
        _hitDigit = hit;
        _shotQueued = _reveal < 1f;
        if (!_shotQueued)
            _emission = 1f;

        _changedContacts = contacts;
        _scatterContacts = contacts & ~(1 << hit);
        _resultColor = color;
        _resultAge = -ImpactTime * ShotDuration;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        if (_revealing)
        {
            _reveal = MathF.Min(1f, _reveal + args.DeltaSeconds / DeployDuration);
            _revealing = _reveal < 1f;
        }

        if (_aimDuration > 0f)
            _aimProgress = MathF.Min(1f, _aimProgress + args.DeltaSeconds / _aimDuration);

        if (_shotQueued && _reveal >= 1f)
        {
            _shotQueued = false;
            _emission = 1f;
        }
        else
        {
            _emission = Online ? MathF.Max(0f, _emission - args.DeltaSeconds / ShotDuration) : 0f;
            if (!_shotQueued && _changedContacts != 0 && _resultAge < FeedbackEnd)
            {
                var previous = _resultAge;
                _resultAge = MathF.Min(FeedbackEnd, _resultAge + args.DeltaSeconds);
                if (previous < 0f && _resultAge >= 0f)
                    ContactsReached?.Invoke(_changedContacts & ~_scatterContacts, _resultColor);
                if (_scatterContacts != 0 && previous < ScatterFlight && _resultAge >= ScatterFlight)
                    ContactsReached?.Invoke(_scatterContacts, _resultColor);
            }
        }

        var width = PixelSize.X;
        if (width <= 0)
            return;

        var unit = UIScale;
        var inset = RailInset * unit;
        var spacing = (width - 2 * inset) / ContactCount;
        var margin = TravelMargin(width, unit);
        var destination = Online ? Math.Clamp(ContactX(Digit, inset, spacing), margin, width - margin) / width : 0.5f;
        if (destination != _travelTo)
        {
            _travelFrom = CarriagePosition;
            _travelTo = destination;
            _travelProgress = 1f;
        }

        var travelTime = 0.13f + 0.32f * MathF.Abs(_travelTo - _travelFrom);
        _travelProgress = MathF.Min(1f, _travelProgress + args.DeltaSeconds / travelTime);
    }

    protected override void Paint(DrawingHandleScreen handle)
    {
        var (width, height) = PixelSize;
        var unit = UIScale;
        if (width < 132 * unit || height < 110 * unit)
            return;

        var signal = Resonance ? GenomeTraceControl.Red : GenomeSpliceControl.Amber;
        var canScatter = Online && GeneticsPulseRules.DeviationChance(Heat, Focus) > 0;
        var inset = RailInset * unit;
        var step = (width - 2 * inset) / ContactCount;
        var tray = MathF.Round(height - 31 * unit);
        var target = new Vector2(ContactX(Digit, inset, step), tray + 2 * unit);
        var margin = TravelMargin(width, unit);
        var parkedX = Math.Clamp(width * CarriagePosition, margin, width - margin);
        var rail = SmoothStep(Math.Clamp(_reveal / RailStage, 0f, 1f));
        var carriage = SmoothStep(Math.Clamp((_reveal - RailStage) / (1f - RailStage), 0f, 1f));
        var carriageX = MathHelper.Lerp(-66 * unit, parkedX, carriage);
        var pivot = new Vector2(MathF.Round(carriageX), 49 * unit);
        var aim = Online ? Vector2.Normalize(target - pivot) : Vector2.UnitY;
        var nozzle = pivot + aim * (17 * unit);

        DrawFrame(handle, width, height, tray, unit);
        for (var y = 66 * unit; y < tray - 11 * unit; y += 28 * unit)
            handle.DrawLine(new Vector2(inset, y), new Vector2(width - inset, y), Edge.WithAlpha(0.19f));
        for (var index = 0; index < ContactCount; index++)
        {
            var x = ContactX(index, inset, step);
            var ink = Online && Digit == index ? signal : Metal.WithAlpha(0.36f);
            handle.DrawRect(new UIBox2(x - unit, tray - 17 * unit, x + unit, tray - 12 * unit), ink);
        }

        if (BeamIntensity > 0f)
        {
            var impact = new Vector2(ContactX(_hitDigit, inset, step), target.Y);
            DrawBeam(handle, nozzle, impact, _hitDigit == Digit ? signal : _resultColor, unit);
        }

        if (_aimDuration > 0f && carriage > 0f)
            DrawAim(handle, target, step, signal.WithAlpha(carriage), unit);

        DrawGuide(handle, width, rail, unit);
        if (carriage > 0f)
            DrawCarriage(handle, pivot, aim, nozzle, signal, unit);
        var hasFeedback = _changedContacts != 0 && _resultAge < FeedbackEnd;
        for (var index = 0; index < ContactCount; index++)
        {
            var x = ContactX(index, inset, step);
            var active = Online && Digit == index;
            var adjacent = !Writing && !hasFeedback && canScatter && Math.Abs(Digit - index) == 1;
            var glow = active ? signal : adjacent ? GenomeTraceControl.Red : Metal;
            var bit = 1 << index;
            var delay = (_scatterContacts & bit) != 0 ? ScatterFlight : 0f;
            var duration = delay > 0f ? ScatterHold : ContactHold;
            var contactAge = _resultAge - delay;
            var result = Online && !_shotQueued && (_changedContacts & bit) != 0 && contactAge >= 0f
                ? MathF.Max(0f, 1f - contactAge / duration)
                : 0f;
            DrawSocket(handle, x, tray, step, unit, glow, active, adjacent, result);
        }

        if (hasFeedback && !_shotQueued && _scatterContacts != 0 && _resultAge >= 0f)
            DrawScatter(handle, inset, step, tray, unit);
    }

    private static float SmoothStep(float value) => value * value * (3f - 2f * value);

    private static float ContactX(int index, float inset, float spacing) => MathF.Round(inset + (index + 0.5f) * spacing);

    private static float TravelMargin(float width, float unit) =>
        MathF.Min(width * 0.5f, (RailInset + StopHalfWidth + GripOffset + GripHalfWidth + 2f) * unit);

    private void DrawFrame(DrawingHandleScreen handle, float width, float height, float tray, float unit)
    {
        var border = new UIBox2(unit, unit, width - unit, height - unit);
        PaintPanel(handle, border, unit, Case, SteelLip, false);
        var glass = new UIBox2(7 * unit, 46 * unit, width - 7 * unit, tray + 16 * unit);
        PaintPanel(handle, glass, unit, Chamber, BlueSteel, true);
        handle.DrawLine(new Vector2(9 * unit, 8 * unit), new Vector2(width - 9 * unit, 8 * unit), RailHighlight.WithAlpha(0.5f));
        _skin.Plate(handle, new UIBox2(9 * unit, tray + 16 * unit, width - 9 * unit, height - 8 * unit),
            0f, Panel, Edge, BlueSteel);
        handle.DrawLine(new Vector2(9 * unit, tray + 16 * unit), new Vector2(width - 9 * unit, tray + 16 * unit), Edge);
        handle.DrawLine(new Vector2(9 * unit, height - 8 * unit), new Vector2(width - 9 * unit, height - 8 * unit), Cavity);
        var charged = (Heat * 8 + GeneticsPulseRules.MaximumHeat - 1) / GeneticsPulseRules.MaximumHeat;
        var heatColor = Heat > 70 ? GenomeTraceControl.Red : GenomeSpliceControl.Copper;
        for (var index = 0; index < 8; index++)
        {
            var x = width * 0.5f + (index - 3.5f) * 7 * unit;
            handle.DrawRect(new UIBox2(x - 1.5f * unit, height - 13 * unit, x + 1.5f * unit, height - 9 * unit),
                index < charged ? heatColor : Cavity);
        }
    }

    private void DrawGuide(DrawingHandleScreen handle, float width, float progress, float unit)
    {
        _skin.Plate(handle, new UIBox2(10 * unit, 13 * unit, width - 10 * unit, 42 * unit), 5 * unit, Cavity, Edge, BlueSteelShadow);
        var left = 20 * unit;
        var end = MathHelper.Lerp(left, width - left, progress);
        if (progress > 0f)
        {
            for (var rail = 0; rail < 2; rail++)
            {
                var top = (19 + rail * 10) * unit;
                handle.DrawRect(new UIBox2(left, top, end, top + 5 * unit), BlueSteelLight);
                handle.DrawRect(new UIBox2(left, top, end, top + unit), RailHighlight.WithAlpha(0.74f));
                handle.DrawRect(new UIBox2(left, top + 4 * unit, end, top + 5 * unit), BlueSteel);
            }
            if (progress < 1f)
            {
                var cap = new UIBox2(MathF.Max(left, end - 7 * unit), 17 * unit, end + 2 * unit, 36 * unit);
                _skin.Plate(handle, cap, unit, BlueSteel, RailHighlight);
            }
        }

        for (var side = 0; side < 2; side++)
        {
            var x = side == 0 ? RailInset * unit : width - RailInset * unit;
            _skin.Plate(handle, new UIBox2(x - StopHalfWidth * unit, 15 * unit, x + StopHalfWidth * unit, 38 * unit),
                3 * unit, BlueSteelShadow, BlueSteelLight, BlueSteel);
            handle.DrawRect(new UIBox2(x - 2 * unit, 19 * unit, x + 2 * unit, 34 * unit), Cavity);
        }
    }

    private void DrawCarriage(DrawingHandleScreen handle, Vector2 pivot, Vector2 aim, Vector2 nozzle, Color signal, float unit)
    {
        var output = Online ? signal : Metal.WithAlpha(0.28f);
        var idlePower = Writing ? 0.78f : 0.64f;
        var light = output.WithAlpha(output.A * (idlePower + (1f - idlePower) * BeamIntensity));

        for (var side = -1; side <= 1; side += 2)
        {
            var grip = GripOffset * side;
            _skin.Plate(handle, Part(grip - GripHalfWidth, -32, grip + GripHalfWidth, -12), 4 * unit, BlueSteelShadow, Metal, BlueSteel);
            handle.DrawRect(Part(grip - 8, -29, grip + 8, -26), BlueSteelLight);
            handle.DrawRect(Part(grip - 8, -19, grip + 8, -16), BlueSteelLight);
        }

        _skin.Plate(handle, Part(-43, -38, 43, -3), 7 * unit, BlueSteel, RailHighlight, BlueSteelLight);
        handle.DrawRect(Part(-33, -35, 33, -34), RailHighlight.WithAlpha(0.60f));
        handle.DrawRect(Part(-32, -8, 32, -6), Case);
        _skin.Plate(handle, Part(-19, -31, 19, -14), 3 * unit, Cavity, BlueSteel, BlueSteelShadow);
        for (var row = 0; row < 3; row++)
        {
            var y = -29 + 5 * row;
            handle.DrawRect(Part(-36, y, -25, y + 2), Case);
            handle.DrawRect(Part(25, y, 36, y + 2), Case);
        }
        for (var index = 0; index < 4; index++)
        {
            var x = (index - 1.5f) * 8f;
            var lit = _aimDuration > 0f ? _aimProgress >= (index + 1) / 4f : Online && index < Strength;
            handle.DrawRect(Part(x - 2.5f, -26, x + 2.5f, -19), lit ? light : BlueSteelLight);
        }

        _skin.Plate(handle, Part(-15, -12, 15, 5), 4 * unit, BlueSteelShadow, BlueSteelLight, BlueSteel);
        _skin.Stroke(handle, pivot, nozzle, 16 * unit, Metal);
        _skin.Stroke(handle, pivot + aim * unit, nozzle - aim * unit, 14 * unit, Case);
        _skin.Stroke(handle, pivot + aim * 4 * unit, pivot + aim * 8 * unit, 18 * unit, BlueSteelLight);
        _skin.Stroke(handle, nozzle - aim * 5 * unit, nozzle - aim * 2 * unit, 17 * unit, BlueSteel);
        _skin.Stroke(handle, nozzle - aim * 2 * unit, nozzle + aim * 0.5f * unit, (Focus == GeneticsBeamMode.Focused ? 8 : 11) * unit, light);

        UIBox2 Part(float left, float top, float right, float bottom) =>
            new(pivot.X + left * unit, pivot.Y + top * unit, pivot.X + right * unit, pivot.Y + bottom * unit);
    }

    private void DrawAim(DrawingHandleScreen handle, Vector2 target, float spacing, Color signal, float unit)
    {
        var progress = SmoothStep(_aimProgress);
        var minimum = (Focus == GeneticsBeamMode.Focused ? 6 : 18) * unit;
        var offset = MathF.Round(MathHelper.Lerp(MathF.Max(minimum, spacing * 0.56f), minimum, progress));
        var pixel = MathF.Max(1, MathF.Round(unit));
        var top = MathF.Round(target.Y - 29 * unit);
        var bottom = top + 8 * pixel;
        for (var side = -1; side <= 1; side += 2)
        {
            var edge = target.X + side * offset;
            var inside = edge - side * 4 * pixel;
            handle.DrawRect(new UIBox2(edge - pixel, top, edge + pixel, bottom), signal);
            handle.DrawRect(new UIBox2(MathF.Min(edge, inside), top, MathF.Max(edge, inside), top + 2 * pixel), signal);
        }
    }

    private void DrawBeam(DrawingHandleScreen handle, Vector2 start, Vector2 target, Color signal, float unit)
    {
        var travel = (1f - _emission) / ImpactTime;
        var front = Math.Clamp(travel, 0f, 1f);
        var back = Math.Clamp(travel - 0.38f, 0f, 1f);
        if (front > back)
        {
            var width = (2f + Strength * 0.5f + (Focus == GeneticsBeamMode.Focused ? 0f : 1.2f)) * unit;
            var tail = Vector2.Lerp(start, target, back);
            var tip = Vector2.Lerp(start, target, front);
            _skin.Stroke(handle, tail, tip, width, signal);
        }

        if (front < 1f)
            return;

        var extent = new Vector2(3f * unit);
        handle.DrawRect(new UIBox2(target - extent, target + extent), signal.WithAlpha(MathF.Min(1f, _emission * 2.4f)));
    }

    private void DrawScatter(DrawingHandleScreen handle, float inset, float spacing, float tray, float unit)
    {
        var origin = new Vector2(ContactX(_emissionDigit, inset, spacing), tray - 8 * unit);
        var progress = Math.Clamp(_resultAge / ScatterFlight, 0f, 1f);
        var tail = MathF.Max(0f, progress - 0.38f);
        var opacity = progress < 1f ? 1f : MathF.Max(0f, 1f - (_resultAge - ScatterFlight) / ScatterHold);
        for (var index = 0; index < ContactCount; index++)
        {
            if ((_scatterContacts & (1 << index)) == 0)
                continue;

            var target = new Vector2(ContactX(index, inset, spacing), origin.Y);
            var bend = (origin + target) * 0.5f - Vector2.UnitY * Math.Clamp(spacing * 0.78f, 30 * unit, 66 * unit);
            DrawArc(0f, progress, 1.8f * unit, _resultColor.WithAlpha(0.55f * opacity));
            if (progress < 1f)
            {
                DrawArc(tail, progress, 4f * unit, _resultColor);
                DrawArc(MathF.Max(0f, progress - 0.16f), progress, 2.4f * unit, ScatterHead);
                var head = Arc(progress);
                handle.DrawRect(UIBox2.FromDimensions(head.X - 2 * unit, head.Y - 2 * unit, 4 * unit, 4 * unit), ScatterHead);
            }
            else
            {
                var radius = (3f + 4f * (1f - opacity)) * unit;
                var extent = new Vector2(radius, 3 * unit);
                handle.DrawRect(new UIBox2(target - extent, target + extent), ScatterHead.WithAlpha(opacity), false);
            }

            Vector2 Arc(float t) => Vector2.Lerp(Vector2.Lerp(origin, bend, t), Vector2.Lerp(bend, target, t), t);

            void DrawArc(float first, float last, float width, Color tint)
            {
                var previous = Arc(first);
                var pieces = Math.Max(1, (int) MathF.Ceiling((last - first) * 14f));
                for (var piece = 1; piece <= pieces; piece++)
                {
                    var point = Arc(MathHelper.Lerp(first, last, (float) piece / pieces));
                    _skin.Stroke(handle, previous, point, width, tint);
                    previous = point;
                }
            }
        }
    }

    private void DrawSocket(DrawingHandleScreen handle, float x, float y, float spacing, float unit, Color signal,
        bool active, bool adjacent, float result)
    {
        var half = MathF.Round(spacing * 0.37f);
        var rect = new UIBox2(x - half, y - 8 * unit, x + half, y + 12 * unit);
        var lit = active || adjacent;
        var fill = Color.InterpolateBetween(Panel, signal, active ? 0.24f : adjacent ? 0.12f : 0f);
        fill = Color.InterpolateBetween(fill, _resultColor, 0.70f * result);
        var border = Color.InterpolateBetween(lit ? signal : Edge, _resultColor, result);
        _skin.Plate(handle, rect, 4 * unit, fill, border, Color.InterpolateBetween(fill, BlueSteelLight, 0.30f));
        var strip = Color.InterpolateBetween(lit ? signal : Metal.WithAlpha(0.43f), _resultColor, result);
        handle.DrawRect(new UIBox2(x - half + 5 * unit, rect.Top + 2 * unit, x + half - 5 * unit, rect.Top + 4 * unit), strip);
        var center = y + MathF.Round(3 * unit);
        var outer = MathF.Round(7 * unit);
        var inner = MathF.Round(3 * unit);
        var thick = MathF.Max(1f, MathF.Round(unit));
        handle.DrawRect(new UIBox2(x - outer, center - 3 * thick, x + outer, center + 3 * thick), Cavity);
        handle.DrawRect(new UIBox2(x - inner, center - thick, x + inner, center + thick), strip);
    }
}
