// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client.DeadSpace.Changeling;

public sealed partial class ChangelingGenomeWindow : DefaultWindow
{
    private readonly PanelContainer _cover;
    public BoxContainer Body { get; }

    public ChangelingGenomeWindow()
    {
        Title = Loc.GetString("changeling-genome-title");
        MinSize = new Vector2(620, 550);
        SetSize = new Vector2(790, 626);
        Contents.Margin = new Thickness(0);
        _cover = new PanelContainer { PanelOverride = Shell("dormant", 8) };
        var resources = IoCManager.Resolve<IResourceCache>();
        var backdrop = resources.GetResource<RSIResource>("/Textures/_DeadSpace/Changeling/genome_backdrop.rsi").RSI;
        _cover.AddChild(new GenomeBackdrop(backdrop["membrane"].Frame0)
        {
            Margin = new Thickness(8),
            MouseFilter = MouseFilterMode.Ignore,
        });
        Body = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Margin = new Thickness(17, 26, 17, 15),
        };
        _cover.AddChild(Body);
        Contents.AddChild(_cover);
    }

    // The four corners and the eye are separate islands on a solid background.
    // Keep them at native resolution as the window is resized.
    private sealed partial class GenomeBackdrop(Texture texture) : Control
    {
        protected override void Draw(DrawingHandleScreen handle)
        {
            const int corner = 68;
            const int height = 52;
            var right = texture.Width - corner;
            var bottom = texture.Height - height;
            var eyeWidth = texture.Width - 2 * corner;

            handle.DrawTextureRectRegion(texture, PixelSizeBox, new UIBox2(100, 80, 104, 84));
            DrawRegion(0, 0, corner, 0, 0);
            DrawRegion(right, 0, corner, PixelWidth - corner, 0);
            DrawRegion(0, bottom, corner, 0, PixelHeight - height);
            DrawRegion(right, bottom, corner, PixelWidth - corner, PixelHeight - height);
            DrawRegion(corner, bottom, eyeWidth, (PixelWidth - eyeWidth) / 2, PixelHeight - height);

            void DrawRegion(int x, int y, int width, int left, int top)
            {
                var size = new Vector2(width, height);
                var source = UIBox2.FromDimensions(new Vector2(x, y), size);
                var destination = UIBox2.FromDimensions(new Vector2(left, top), size);
                handle.DrawTextureRectRegion(texture, destination, source);
            }
        }
    }

    public void SetForm(string key) => _cover.PanelOverride = Shell(key, 8);

    internal static void StyleInteraction(BaseButton button)
    {
        var idle = Color.FromHex("#e0e0e0");
        button.ModulateSelfOverride = idle;
        button.OnMouseEntered += _ => button.ModulateSelfOverride = Color.White;
        button.OnMouseExited += _ => button.ModulateSelfOverride = idle;
        button.OnButtonDown += _ => button.ModulateSelfOverride = Color.FromHex("#aaaaaa");
        button.OnButtonUp += _ => button.ModulateSelfOverride = button.IsHovered ? Color.White : idle;
    }

    private static Texture Chrome(string key)
    {
        var cache = IoCManager.Resolve<IResourceCache>();
        var rsi = cache.GetResource<RSIResource>("/Textures/_DeadSpace/Changeling/genome_chrome.rsi").RSI;
        return rsi[key].Frame0;
    }

    internal static StyleBoxTexture Shell(string key, int inset)
    {
        var style = new StyleBoxTexture { Texture = Chrome(key), Mode = StyleBoxTexture.StretchMode.Stretch };
        style.SetPatchMargin(StyleBox.Margin.All, inset);
        style.SetContentMarginOverride(StyleBox.Margin.All, 0);
        return style;
    }
}
