// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.Resources;
using Content.Client.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using static Content.Client.Stylesheets.StylesheetHelpers;
using static Content.Client.DeadSpace.Genetics.GenomeConsoleSkin;

namespace Content.Client.DeadSpace.Genetics;

internal static class GeneticsTerminalTheme
{
    private static readonly string[] Fonts =
    [
        "/Fonts/Bedstead/Bedstead.otf",
        "/Fonts/NotoSans/NotoSans-Regular.ttf",
        "/Fonts/NotoSans/NotoSansSymbols2-Regular.ttf",
    ];

    internal static Font PixelFont(int size) => IoCManager.Resolve<IResourceCache>().GetFont(Fonts, size);

    internal static Stylesheet Create()
    {
        var ui = IoCManager.Resolve<IUserInterfaceManager>();
        var text = PixelFont(13);
        var title = PixelFont(16);
        var caption = PixelFont(11);
        var normal = Tile(BlueSteelShadow, BlueSteelLight);
        var hover = Tile(BlueSteel, Color.FromHex("#9BA7AA"));
        var pressed = Tile(SelectedBlue, MonitorBlue, pressed: true);
        var disabled = Tile(Cavity, DeepSeam);

        return new Stylesheet(
        [
            .. ui.Stylesheet?.Rules ?? [],
            E<PanelContainer>().Class(DefaultWindow.StyleClassWindowPanel).Panel(new GenomePanelStyleBox(DeepSeam, SteelLip, true)),
            E<TabContainer>().Prop(TabContainer.StylePropertyPanelStyleBox, new GenomePanelStyleBox(Cavity, DeepSeam, true)),
            E<Label>().Font(text),
            E<Label>().Class(StyleClass.LabelHeading).Font(title),
            E<Label>().Class(StyleClass.LabelKeyText).Font(text),
            E<Label>().Class(StyleClass.LabelSubText).Font(caption),
            E<Label>().Class(StyleClass.LabelMonospaceText).Font(text),
            E<Label>().Class(StyleClass.LabelMonospaceSubHeading).Font(text),
            E<Label>().Class(StyleClass.LabelMonospaceHeading).Font(title),
            E<Label>().Class(OptionButton.StyleClassOptionButton).Font(text),
            E<Label>().Class(ContainerButton.StyleClassButton).Font(text),
            E<ContainerButton>().Class(ContainerButton.StyleClassButton).ParentOf(E<Label>()).Font(text),
            E<RichTextLabel>().Font(text),
            E<ContainerButton>().Class(ContainerButton.StyleClassButton).PseudoNormal().Box(normal).Modulate(Color.White),
            E<ContainerButton>().Class(ContainerButton.StyleClassButton).PseudoHovered().Box(hover).Modulate(Color.White),
            E<ContainerButton>().Class(ContainerButton.StyleClassButton).PseudoPressed().Box(pressed).Modulate(Color.White),
            E<ContainerButton>().Class(ContainerButton.StyleClassButton).PseudoDisabled().Box(disabled).Modulate(Color.White),
            E<CollapsibleHeading>().PseudoNormal().Box(normal),
            E<CollapsibleHeading>().PseudoHovered().Box(hover),
            E<CollapsibleHeading>().PseudoPressed().Box(pressed),
            E<PanelContainer>().Class(OptionButton.StyleClassOptionsBackground).Panel(new GenomePanelStyleBox(DeepSeam, SteelLip, true)),
            E<ScrollBar>().Prop(ScrollBar.StylePropertyTrack, Tile(Cavity, DeepSeam, 2))
                .Prop(ScrollBar.StylePropertyGrabber, Tile(BlueSteelLight, SteelLip, 2)),
            E<TextureButton>().Class(DefaultWindow.StyleClassWindowCloseButton).PseudoNormal().Modulate(Metal),
        ]);
    }

    internal static void Apply(Control control, Stylesheet stylesheet)
    {
        control.Stylesheet = stylesheet;
        ApplyPopups(control, stylesheet);
    }

    private static void ApplyPopups(Control control, Stylesheet stylesheet)
    {
        if (control is OptionButton option && option.OptionsScroll.Parent is { } popup)
            popup.Stylesheet = stylesheet;

        foreach (var child in control.Children)
            ApplyPopups(child, stylesheet);
    }

    private static GenomeKeyStyleBox Tile(Color face, Color edge, float padding = 8f, bool pressed = false) => new(face, edge, pressed)
    {
        ContentMarginLeftOverride = padding,
        ContentMarginRightOverride = padding,
        ContentMarginTopOverride = MathF.Min(padding, 4f),
        ContentMarginBottomOverride = MathF.Min(padding, 4f),
    };
}
