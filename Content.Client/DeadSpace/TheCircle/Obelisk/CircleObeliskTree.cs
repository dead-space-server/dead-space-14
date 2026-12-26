// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.TheCircle.Obelisk;

/// <summary>The obelisk, the nodes under it and the veins between them.</summary>
public sealed class CircleObeliskTree : LayoutContainer
{
    private static readonly Vector2 TreeSize = new(540, 570);
    private static readonly Vector2 TreeRoot = new(270, 108);
    private static readonly SpriteSpecifier Obelisk =
        new SpriteSpecifier.Rsi(new ResPath("/Textures/_DeadSpace/Necromorfs/blackobelisk.rsi"), "active");

    private const int VeinSteps = 28;
    private const float LabelWidth = 170;

    private readonly bool _still;
    private readonly Dictionary<CircleObeliskWindow.RecipeNode, Vein> _veins = new();
    private float _time;

    /// <param name="still">The player asked for less motion.</param>
    public CircleObeliskTree(bool still)
    {
        _still = still;
        SetSize = TreeSize;
    }

    public void Clear()
    {
        RemoveAllChildren();
        _veins.Clear();

        var obelisk = new AnimatedTextureRect { MouseFilter = MouseFilterMode.Ignore };
        obelisk.SetFromSpriteSpecifier(Obelisk);
        AddChild(obelisk);
        SetPosition(obelisk, new Vector2(TreeRoot.X - 28, -6));
    }

    /// <param name="centre">Where the node stands.</param>
    /// <param name="from">The node its vein comes from, or null for the obelisk.</param>
    public void AddNode(CircleObeliskWindow.RecipeNode node, Vector2 centre, string name, Vector2? from)
    {
        var half = CircleObeliskWindow.RecipeNode.NodeSize / 2;
        AddChild(node);
        SetPosition(node, centre - half);

        var label = new Control { SetWidth = LabelWidth, MouseFilter = MouseFilterMode.Ignore };
        var plate = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat { BackgroundColor = Color.FromHex("#0b0607") },
            HorizontalAlignment = HAlignment.Center,
            MouseFilter = MouseFilterMode.Ignore,
        };
        plate.AddChild(new Label
        {
            Text = name,
            FontColorOverride = Color.FromHex("#e2d3bd"),
            Margin = new Thickness(4, 0),
        });
        label.AddChild(plate);
        AddChild(label);
        SetPosition(label, new Vector2(centre.X - LabelWidth / 2, centre.Y + half.Y));

        _veins.Add(node, new Vein(from ?? TreeRoot, centre));
    }

    public void SetLive(CircleObeliskWindow.RecipeNode node, bool live)
    {
        _veins[node].Live = live;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (!_still)
            _time += args.DeltaSeconds;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        // Dead veins first, so that the live ones are not covered.
        foreach (var vein in _veins.Values)
        {
            if (!vein.Live)
                DrawVein(handle, vein);
        }

        foreach (var vein in _veins.Values)
        {
            if (vein.Live)
                DrawVein(handle, vein);
        }
    }

    private void DrawVein(DrawingHandleScreen handle, Vein vein)
    {
        var body = Color.FromHex(vein.Live ? "#6d0d16" : "#2a1a1d");
        for (var i = 0; i <= VeinSteps; i++)
        {
            Dot(handle, vein.At(i / (float) VeinSteps), 14, Color.Black);
        }

        for (var i = 0; i <= VeinSteps; i++)
        {
            Dot(handle, vein.At(i / (float) VeinSteps), 8, body);
        }

        if (!vein.Live)
            return;

        // Drops of fresh blood run from the obelisk to the node.
        for (var i = 0; i < 4; i++)
        {
            var t = (_time * 0.35f + i / 4f) % 1f;
            Dot(handle, vein.At(t), 5, Color.FromHex("#e0202c"));
        }
    }

    private void Dot(DrawingHandleScreen handle, Vector2 centre, float size, Color color)
    {
        // Kept on a two pixel grid to match the pixel art around it.
        var corner = new Vector2(MathF.Round((centre.X - size / 2) / 2) * 2, MathF.Round((centre.Y - size / 2) / 2) * 2);
        handle.DrawRect(UIBox2.FromDimensions(corner * UIScale, new Vector2(size) * UIScale), color);
    }

    private sealed class Vein(Vector2 from, Vector2 to)
    {
        public bool Live;

        public Vector2 At(float t)
        {
            // Leaves downwards or upwards, bends in the middle, straight veins sway a little.
            var middle = (from.Y + to.Y) / 2;
            var sway = Math.Abs(from.X - to.X) < 4 ? 10 : 0;
            var first = new Vector2(from.X + sway, middle);
            var second = new Vector2(to.X - sway, middle);
            var rest = 1 - t;
            return from * (rest * rest * rest) + first * (3 * rest * rest * t) + second * (3 * rest * t * t) + to * (t * t * t);
        }
    }
}
