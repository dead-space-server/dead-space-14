// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.Clickable;
using Content.Client.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid.Prototypes;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Graphics;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Input;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Genetics;

public sealed class IncubatorDiagram : Control
{
    private static readonly ProtoId<ShaderPrototype> DiagramShader = "GeneticsIncubatorDiagram";
    private static readonly Color Screen = Color.FromHex("#141E32");
    private static readonly Color Grid = Color.FromHex("#192740");
    private static readonly Color Frame = Color.FromHex("#41608A");
    private static readonly Color Idle = Color.FromHex("#7DACE5");
    private static readonly Color Active = Color.FromHex("#78F5CD");
    private static readonly Color Hover = Color.FromHex("#F7DA98");
    internal readonly record struct Layer(RSI.State State, RsiDirection Direction, int Frame)
    {
        public Texture Texture => State.GetFrame(Direction, Frame);

        public bool Contains(IClickMapManager clicks, Vector2i pixel)
        {
            var point = new Vector2i(pixel.X * State.Size.X / 32, pixel.Y * State.Size.Y / 32);
            return clicks.IsOccluding(State.RSI, State.StateId, Direction, Frame, point, exact: true);
        }
    }

    private readonly IClickMapManager _clicks = IoCManager.Resolve<IClickMapManager>();
    private readonly List<(LimbZone Zone, Layer Sprite)> _layers = [];
    private readonly List<Layer> _tail = [];
    private LimbZone? _hover;
    private ShaderInstance? _diagram;

    internal bool TailSelected { get; set; }
    internal bool HoveringTail { get; private set; }
    internal event Action? TailPicked;

    internal LimbZone Region { get; set; }
    internal event Action<LimbZone>? Picked;
    internal event Action<LimbZone?>? Preview;

    public IncubatorDiagram()
    {
        MinSize = new Vector2(220, 210);
        MouseFilter = MouseFilterMode.Stop;
        RectClipContent = true;
    }

    internal void SetSpecies(IPrototypeManager prototypes, string id, SurgeryAppendageComponent? tail, bool sideView)
    {
        _layers.Clear();
        _tail.Clear();
        _hover = null;
        HoveringTail = false;
        if (!prototypes.TryIndex<SpeciesPrototype>(id, out var species) ||
            !prototypes.TryIndex(species.SpriteSet, out var sprites))
            return;

        if (tail != null)
        {
            foreach (var (layer, _) in TailLayers(prototypes, tail, sideView ? RsiDirection.East : RsiDirection.South))
                _tail.Add(layer);
        }

        foreach (var (zone, layer) in AnalyzerLimbView.Layers)
        {
            if (sprites.Sprites.TryGetValue(layer, out var name) &&
                prototypes.TryIndex<HumanoidSpeciesSpriteLayer>(name, out var sprite) &&
                ReadFrame(sprite.BaseSprite) is { } texture)
                _layers.Add((zone, texture));
        }

        if (!prototypes.TryIndex(species.MarkingPoints, out var points))
            return;

        foreach (var (category, defaults) in points.Points)
        {
            if (category is not (MarkingCategories.HeadTop or MarkingCategories.HeadSide or MarkingCategories.Snout))
                continue;
            foreach (var markingId in defaults.DefaultMarkings)
            {
                if (!prototypes.TryIndex(markingId, out var marking))
                    continue;
                foreach (var sprite in marking.Sprites)
                {
                    if (ReadFrame(sprite) is { } texture)
                        _layers.Add((LimbZone.Head, texture));
                }
            }
        }
    }

    private static Layer? ReadFrame(SpriteSpecifier? sprite, RsiDirection direction = RsiDirection.South)
    {
        if (sprite is not SpriteSpecifier.Rsi rsi)
            return null;
        var sheet = IoCManager.Resolve<IResourceCache>().GetResource<RSIResource>(SpriteSpecifierSerializer.TextureRoot / rsi.RsiPath).RSI;
        if (!sheet.TryGetState(rsi.RsiState, out var state))
            return null;
        return new Layer(state, direction, direction == RsiDirection.East ? state.DelayCount - 1 : 0);
    }

    internal static IEnumerable<(Layer Sprite, Color Tint)> TailLayers(IPrototypeManager prototypes,
        SurgeryAppendageComponent tail, RsiDirection direction)
    {
        foreach (var mark in tail.Markings)
        {
            if (!prototypes.TryIndex<MarkingPrototype>(mark.MarkingId, out var marking))
                continue;
            for (var i = 0; i < marking.Sprites.Count; i++)
            {
                if (ReadFrame(marking.Sprites[i], direction) is { } layer)
                    yield return (layer, i < mark.MarkingColors.Count ? mark.MarkingColors[i] : Color.White);
            }
        }
    }

    private float Zoom => MathF.Max(1, MathF.Floor(MathF.Min(Size.X, Size.Y) / 32));
    private Vector2 Origin => new Vector2(MathF.Floor(Width / 2), MathF.Floor(Height / 2)) - new Vector2(16, 17) * Zoom;

    private (LimbZone? Zone, bool Tail) TargetAt(Vector2 position)
    {
        var pixel = (position - Origin) / Zoom;
        if (_tail.Count != 0 && pixel.X is >= 0 and < 32 && pixel.Y is >= 0 and < 32)
        {
            var point = new Vector2i((int) pixel.X, (int) pixel.Y);
            foreach (var tail in _tail)
            {
                if (!tail.Contains(_clicks, point))
                    continue;

                for (var i = _layers.Count - 1; i >= 0; i--)
                {
                    var (body, layer) = _layers[i];
                    if (!layer.Contains(_clicks, point))
                        continue;
                    return (body switch
                    {
                        LimbZone.Eyes or LimbZone.Mouth => LimbZone.Head,
                        LimbZone.Torso when point.Y >= 18 => LimbZone.Groin,
                        _ => body,
                    }, false);
                }

                return (null, true);
            }
        }

        var zone = LimbDollLayout.SpriteHit(pixel);
        return (zone is LimbZone.Mouth or LimbZone.Eyes ? LimbZone.Head : zone, false);
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        var (zone, tail) = TargetAt(args.RelativePosition);
        if (_hover == zone && HoveringTail == tail)
            return;
        _hover = zone;
        HoveringTail = tail;
        Preview?.Invoke(zone);
    }

    protected override void MouseExited()
    {
        base.MouseExited();
        _hover = null;
        HoveringTail = false;
        Preview?.Invoke(null);
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (args.Function != EngineKeyFunctions.UIClick)
            return;
        var (zone, tail) = TargetAt(args.RelativePosition);
        if (tail)
            TailPicked?.Invoke();
        else if (zone != null)
            Picked?.Invoke(zone.Value);
        else
            return;
        args.Handle();
    }

    internal static void DrawGrid(DrawingHandleScreen handle, Vector2 size, float unit)
    {
        handle.DrawRect(UIBox2.FromDimensions(Vector2.Zero, size), Screen);
        var spacing = 32 * unit;
        for (var x = size.X / 2 % spacing; x < size.X; x += spacing)
            handle.DrawLine(new Vector2(x, 0), new Vector2(x, size.Y), Grid);
        for (var y = size.Y / 2 % spacing; y < size.Y; y += spacing)
            handle.DrawLine(new Vector2(0, y), new Vector2(size.X, y), Grid);

        for (var i = 0; i < 4; i++)
        {
            var dx = (i & 1) == 0 ? 1 : -1;
            var dy = i < 2 ? 1 : -1;
            var corner = size / 2 - new Vector2(dx, dy) * (size / 2 - new Vector2(11 * unit));
            handle.DrawLine(corner, corner + new Vector2(dx * 18 * unit, 0), Frame);
            handle.DrawLine(corner, corner + new Vector2(0, dy * 18 * unit), Frame);
        }
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        var unit = UIScale;
        DrawGrid(handle, Size * unit, unit);
        var box = UIBox2.FromDimensions(Origin * unit, new Vector2(32 * Zoom * unit));
        Color Tint(LimbZone zone) => zone == _hover && (zone != Region || TailSelected) ? Hover :
            zone == Region && !TailSelected ? Active : Idle;
        var previous = handle.GetShader();
        _diagram ??= IoCManager.Resolve<IPrototypeManager>().Index(DiagramShader).Instance();
        handle.UseShader(_diagram);
        foreach (var tail in _tail)
            handle.DrawTextureRect(tail.Texture, box, TailSelected ? Active : HoveringTail ? Hover : Idle);

        foreach (var (zone, layer) in _layers)
        {
            var texture = layer.Texture;
            if (zone != LimbZone.Torso)
            {
                handle.DrawTextureRect(texture, box, zone == LimbZone.Eyes ? Color.White : Tint(zone));
                continue;
            }

            var cut = 18f / 32f;
            var middle = box.Top + box.Height * cut;
            var row = texture.Height * cut;
            handle.DrawTextureRectRegion(texture, new UIBox2(box.Left, box.Top, box.Right, middle),
                new UIBox2(0, 0, texture.Width, row), Tint(LimbZone.Torso));
            handle.DrawTextureRectRegion(texture, new UIBox2(box.Left, middle, box.Right, box.Bottom),
                new UIBox2(0, row, texture.Width, texture.Height), Tint(LimbZone.Groin));
        }
        handle.UseShader(previous);
    }
}
