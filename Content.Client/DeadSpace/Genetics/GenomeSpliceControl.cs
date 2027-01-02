// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using static Content.Client.DeadSpace.Genetics.GenomeConsoleSkin;

namespace Content.Client.DeadSpace.Genetics;

public sealed class GenomeSpliceControl : GenomePixelDisplay
{
    internal const int BankSize = 16;
    private const int Stations = BankSize * 2;
    private const float Inset = 0.065f;
    private static readonly ProtoId<ShaderPrototype> TubeShader = "GeneticsSampleTube";
    private static readonly Color DnaGlass = Color.FromHex("#2A5256");
    private static readonly Color DnaRim = Color.FromHex("#95AA9E");
    private static readonly Color RnaGlass = Color.FromHex("#494182");
    private static readonly Color RnaRim = Color.FromHex("#9C8BDB");
    private static readonly Color RnaStain = Color.FromHex("#CEAAED");
    private readonly GenomeHelix _helix = new();
    private readonly GenomeConsoleSkin _skin = new();
    private ShaderInstance? _dnaTube;
    private ShaderInstance? _rnaTube;
    private ShaderInstance? _dnaLiquid;
    private ShaderInstance? _rnaLiquid;
    private float _rotation;
    private float _pulse;
    private int _hover = -1;

    internal static readonly Color Chassis = Color.FromHex("#12161D");
    internal static readonly Color Copper = Color.FromHex("#FFB693");
    internal static readonly Color Scan = Color.FromHex("#A9C6FF");
    internal static readonly Color Steel = Color.FromHex("#5E718E");
    internal static readonly Color Amber = Color.InterpolateBetween(Color.FromHex("#E88A36"), Color.FromHex("#EDDFA6"), 0.62f);
    internal bool Online;
    internal bool Writing;
    internal int VoiceAddress = -1;
    internal int FirstAddress;
    internal int SegmentCount;
    internal int LockedAddress = -1;
    internal event Action<int>? SegmentSelected;

    public GenomeSpliceControl()
    {
        MouseFilter = MouseFilterMode.Stop;
        RectClipContent = true;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        if (Online && LockedAddress < 0)
            _rotation = (_rotation + args.DeltaSeconds) % 4f;
        _pulse = Math.Max(0f, _pulse - args.DeltaSeconds * 1.8f);
    }

    internal void Flash()
    {
        _pulse = 1f;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (!Online || Writing || args.Function != EngineKeyFunctions.UIClick)
            return;

        var index = SegmentAt(args.RelativePosition.Y);
        if (index < 0)
            return;

        SegmentSelected?.Invoke(FirstAddress + index);
        args.Handle();
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        _hover = SegmentAt(args.RelativePosition.Y);
    }

    protected override void MouseExited()
    {
        base.MouseExited();
        _hover = -1;
    }

    private int SegmentAt(float y)
    {
        if (Size.Y <= 0)
            return -1;

        var index = (int) MathF.Floor((y / Size.Y - Inset) * BankSize / (1 - 2 * Inset));
        return index >= 0 && index < SegmentCount ? index : -1;
    }

    private static float StationPosition(int station) => Inset + station * (1 - 2 * Inset) / Stations;

    private float HelixRadius => MathF.Min(56 * UIScale, MathF.Min(PixelSize.X * 0.18f, PixelSize.Y * 0.14f));
    private float HelixAngle => _rotation * MathF.Tau / 4f + FirstAddress * 0.15f;
    private const float HelixTurns = 2.35f;

    internal Vector2? BranchOrigin()
    {
        var index = LockedAddress - FirstAddress;
        if (!Online || index < 0 || index >= SegmentCount)
            return null;

        var station = index * 2 + 1;
        var angle = HelixAngle + station * HelixTurns * MathF.Tau / Stations;
        var x = MathF.Round(PixelSize.X * 0.36f) + MathF.Abs(MathF.Sin(angle)) * HelixRadius;
        return new Vector2(x, StationPosition(station) * PixelSize.Y);
    }

    protected override void Paint(DrawingHandleScreen handle)
    {
        var (width, height) = PixelSize;
        var unit = UIScale;
        if (width < 32 * unit || height < 40 * unit)
            return;

        var center = MathF.Round(width * 0.36f);
        var transcript = MathF.Round(width * 0.76f);
        var radius = HelixRadius;
        var angle = _rotation * MathF.Tau / 4f;
        var tone = Online ? 1f : 0.35f;
        handle.DrawRect(PixelSizeBox, Chassis);
        _skin.Plate(handle, new UIBox2(5 * unit, 5 * unit, width - 5 * unit, height - 5 * unit),
            3 * unit, Chassis, Steel.WithAlpha(0.65f));
        var dnaTube = TubeBounds(center, radius * 1.12f + 10 * unit);
        var rnaTube = TubeBounds(transcript, radius * 0.55f + 7 * unit);
        DrawGlass(handle, ref _dnaTube, dnaTube, DnaGlass, DnaRim);
        DrawGlass(handle, ref _rnaTube, rnaTube, RnaGlass, RnaRim);

        for (var segment = 0; segment < SegmentCount; segment++)
            DrawSegment(segment);

        var highlight = LockedAddress < FirstAddress ? -1 : (LockedAddress - FirstAddress) * 2 + 1;
        var start = StationPosition(0) * height;
        var span = StationPosition(Stations) * height - start;
        _helix.DrawDna(handle, new Vector2(center, start), Vector2.UnitY, span, radius,
            Stations, HelixTurns, HelixAngle, unit, tone, FirstAddress,
            firstHighlight: highlight, lastHighlight: highlight);
        _helix.DrawRna(handle, new Vector2(transcript, start), Vector2.UnitY, span, radius * 0.32f, Stations,
            angle, unit, tone, RnaStain, highlight: highlight);

        DrawGlass(handle, ref _dnaLiquid, dnaTube, DnaGlass, DnaRim, front: true);
        DrawGlass(handle, ref _rnaLiquid, rnaTube, RnaGlass, RnaRim, front: true);
        DrawCap(handle, dnaTube, DnaRim, MintSteelShadow, MintSteel);
        DrawCap(handle, rnaTube, RnaRim, PurpleSteelShadow, RnaGlass);

        void DrawSegment(int segment)
        {
            var top = StationPosition(segment * 2) * height + unit;
            var bottom = StationPosition(segment * 2 + 2) * height - unit;
            var locked = LockedAddress == FirstAddress + segment;
            var hovered = _hover == segment;
            var voice = VoiceAddress == FirstAddress + segment;
            var lamp = voice ? GenomeTraceControl.Red : locked ? Amber : hovered ? Scan : Steel;
            var bounds = new UIBox2(12 * unit, top, width - 12 * unit, bottom);
            if (locked || hovered || voice)
                handle.DrawRect(bounds, lamp.WithAlpha(voice ? 0.53f : locked ? 0.24f + 0.42f * _pulse : 0.17f));
            if (locked)
                handle.DrawLine(bounds.TopLeft, bounds.TopRight, lamp.WithAlpha(0.85f));

            var middle = (top + bottom) * 0.5f;
            Pad(handle, new Vector2(17 * unit, middle), lamp.WithAlpha(locked || hovered || voice ? 0.9f : 0.45f), unit);
            Pad(handle, new Vector2(width - 17 * unit, middle), lamp.WithAlpha(locked || hovered || voice ? 0.9f : 0.45f), unit);
            handle.DrawLine(new Vector2(23 * unit, bottom), new Vector2(width - 23 * unit, bottom), lamp.WithAlpha(0.15f));
        }
    }

    private UIBox2 TubeBounds(float center, float halfWidth) =>
        new(center - halfWidth, 16 * UIScale, center + halfWidth, PixelSize.Y - 8 * UIScale);

    private void DrawGlass(DrawingHandleScreen handle, ref ShaderInstance? instance, UIBox2 tube, Color glass, Color rim,
        bool front = false)
    {
        var shader = instance ??= IoCManager.Resolve<IPrototypeManager>().Index(TubeShader).InstanceUnique();
        shader.SetParameter("tubeSize", tube.Size);
        shader.SetParameter("unit", UIScale);
        shader.SetParameter("shadow", Chassis);
        shader.SetParameter("glass", glass);
        shader.SetParameter("rim", rim);
        shader.SetParameter("frontLayer", front ? 1f : 0f);

        var previous = handle.GetShader();
        handle.UseShader(shader);
        handle.DrawRect(tube, Color.White);
        handle.UseShader(previous);
    }

    private void DrawCap(DrawingHandleScreen handle, UIBox2 tube, Color rim, Color capShade, Color capFace)
    {
        var unit = UIScale;
        var left = tube.Left - 2 * unit;
        var right = tube.Right + 2 * unit;
        var top = tube.Top - 8 * unit;
        var lip = Color.InterpolateBetween(capFace, rim, 0.4f);
        handle.DrawRect(new UIBox2(left + 2 * unit, top, right - 2 * unit, top + 4 * unit), capFace);
        handle.DrawRect(new UIBox2(left, top + 2 * unit, right, top + 10 * unit), capFace);
        handle.DrawRect(new UIBox2(left + 2 * unit, top, right - 8 * unit, top + 2 * unit), lip);
        handle.DrawRect(new UIBox2(left + 2 * unit, top + 8 * unit, right - 2 * unit, top + 12 * unit), capShade);
        handle.DrawRect(new UIBox2(left + 4 * unit, top + 10 * unit, right - 4 * unit, top + 14 * unit), capShade);
        handle.DrawRect(new UIBox2(left + 6 * unit, top + 12 * unit, right - 4 * unit, top + 14 * unit), Chassis);
        for (var index = 0; index < 3; index++)
        {
            var x = right - (6 + 4 * index) * unit;
            handle.DrawRect(new UIBox2(x, top + 4 * unit, x + 2 * unit, top + 8 * unit), capShade);
        }
    }

    protected override void ExitedTree()
    {
        _dnaTube?.Dispose();
        _rnaTube?.Dispose();
        _dnaLiquid?.Dispose();
        _rnaLiquid?.Dispose();
        _dnaTube = _rnaTube = _dnaLiquid = _rnaLiquid = null;
        base.ExitedTree();
    }

    private static void Pad(DrawingHandleScreen handle, Vector2 point, Color tint, float unit)
    {
        var size = new Vector2(unit * 3, unit * 2);
        handle.DrawRect(new UIBox2(point - size * 1.65f, point + size * 1.65f), tint.WithAlpha(tint.A * 0.24f));
        handle.DrawRect(new UIBox2(point - size, point + size), tint);
    }
}
