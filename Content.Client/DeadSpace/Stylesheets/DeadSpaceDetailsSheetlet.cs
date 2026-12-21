// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.DeadSpace.UserInterface;
using Content.Client.Examine;
using Content.Client.Stylesheets;
using Content.Client.Stylesheets.Stylesheets;
using Content.Client.UserInterface.Controls;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using static Content.Client.Stylesheets.StylesheetHelpers;
using Color = Robust.Shared.Maths.Color;

namespace Content.Client.DeadSpace.Stylesheets;

/// <summary>
/// Small stock controls in the "Dead Space" style: check boxes, scroll bars, tooltips, window close button, top bar
/// buttons, collapsible headings and guidebook cards. Also spaces out the engine's colour selector in every style.
/// </summary>
[CommonSheetlet]
public sealed partial class DeadSpaceDetailsSheetlet : Sheetlet<NanotrasenStylesheet>
{
    [Dependency] private IClyde _clyde = default!;

    /// <summary>A guidebook card; goes together with <see cref="DeadSpaceStyleClass.Surface"/>.</summary>
    public const string StyleClassGuideCard = "DeadSpaceGuideCard";

    private const int CheckBoxSize = 20;

    // White, tinted by the rules below, so one pair of textures serves every projection colour.
    private static Texture? _checkBoxEmpty;
    private static Texture? _checkBoxChecked;

    public override StyleRule[] GetRules(NanotrasenStylesheet sheet, object config)
    {
        var rules = new List<StyleRule>();
        AddColorSelector(rules);

        if (!DeadSpaceStylePalette.Hologram)
            return rules.ToArray();

        AddCheckBoxes(rules);
        AddScrollBars(rules);
        AddTooltips(rules);
        AddTopBar(rules);
        AddGuidebook(rules);

        rules.AddRange(
        [
            E<TextureButton>()
                .Class(DefaultWindow.StyleClassWindowCloseButton)
                .PseudoNormal()
                .Modulate(DeadSpaceStylePalette.Heading),
            E<TextureButton>().Class("RadialMenuCloseButton").Modulate(DeadSpaceStylePalette.Cyan),
            E<TextureButton>().Class("RadialMenuBackButton").Modulate(DeadSpaceStylePalette.Cyan),
            E<TextureRect>().Class(ExternalLinkMark.StyleClassMark).Modulate(DeadSpaceStylePalette.CyanBright),
        ]);

        return rules.ToArray();
    }

    private static void AddColorSelector(List<StyleRule> rules)
    {
        // The engine builds it as root > (header, body) > rows with no gaps and no classes to address them by.
        var root = () => E<ColorSelectorSliders>().ParentOf(E<BoxContainer>());
        var section = () => root().ParentOf(E<BoxContainer>());
        var row = () => section().ParentOf(E<BoxContainer>());

        rules.AddRange(
        [
            root().Prop(BoxContainer.StylePropertySeparation, 6),
            section().Prop(BoxContainer.StylePropertySeparation, 6),
            row().Prop(BoxContainer.StylePropertySeparation, 8),
            row().ParentOf(E<Label>()).MinWidth(28),
            // Wide enough for three digits.
            row().ParentOf(E<SpinBox>()).ParentOf(E<LineEdit>()).SetWidth(60),
        ]);
    }

    private void AddCheckBoxes(List<StyleRule> rules)
    {
        _checkBoxEmpty ??= PaintCheckBox(false);
        _checkBoxChecked ??= PaintCheckBox(true);

        rules.AddRange(
        [
            E<TextureRect>()
                .Class(CheckBox.StyleClassCheckBox)
                .Prop(TextureRect.StylePropertyTexture, _checkBoxEmpty)
                .Prop(Control.StylePropertyModulateSelf, DeadSpaceStylePalette.BorderControl),
            E<TextureRect>()
                .Class(CheckBox.StyleClassCheckBox)
                .Class(CheckBox.StyleClassCheckBoxChecked)
                .Prop(TextureRect.StylePropertyTexture, _checkBoxChecked)
                .Prop(Control.StylePropertyModulateSelf, DeadSpaceStylePalette.BorderHeader),
        ]);
    }

    /// <summary>A thin square frame with a faint fill; a checked one has a solid square inside.</summary>
    private Texture PaintCheckBox(bool isChecked)
    {
        const int inset = 2;
        const int mark = 6;

        using var image = new Image<Rgba32>(CheckBoxSize, CheckBoxSize);
        for (var y = inset; y < CheckBoxSize - inset; y++)
        {
            for (var x = inset; x < CheckBoxSize - inset; x++)
            {
                var edge = Math.Min(Math.Min(x, y), CheckBoxSize - 1 - Math.Max(x, y));
                var solid = edge == inset || isChecked && edge >= mark;
                image[x, y] = new Rgba32((byte) 255, (byte) 255, (byte) 255, solid ? (byte) 255 : (byte) 30);
            }
        }

        return _clyde.LoadTextureFromImage(image, "hologram-checkbox");
    }

    private static void AddScrollBars(List<StyleRule> rules)
    {
        var track = new StyleBoxFlat(DeadSpaceStylePalette.BorderHeader.WithAlpha(0.08f));
        var normal = Grabber(0.35f);
        var hovered = Grabber(0.6f);
        var grabbed = Grabber(0.85f);

        rules.AddRange(
        [
            E<VScrollBar>().Prop(ScrollBar.StylePropertyTrack, track).Prop(ScrollBar.StylePropertyGrabber, normal),
            E<VScrollBar>().Pseudo(ScrollBar.StylePseudoClassHover).Prop(ScrollBar.StylePropertyGrabber, hovered),
            E<VScrollBar>().Pseudo(ScrollBar.StylePseudoClassGrabbed).Prop(ScrollBar.StylePropertyGrabber, grabbed),
            E<HScrollBar>().Prop(ScrollBar.StylePropertyTrack, track).Prop(ScrollBar.StylePropertyGrabber, normal),
            E<HScrollBar>().Pseudo(ScrollBar.StylePseudoClassHover).Prop(ScrollBar.StylePropertyGrabber, hovered),
            E<HScrollBar>().Pseudo(ScrollBar.StylePseudoClassGrabbed).Prop(ScrollBar.StylePropertyGrabber, grabbed),
        ]);
    }

    private static StyleBox Grabber(float alpha)
    {
        return new StyleBoxFlat(DeadSpaceStylePalette.BorderHeader.WithAlpha(alpha))
        {
            // Same thickness as the stock scroll bar, so no list changes its width.
            ContentMarginLeftOverride = 10,
            ContentMarginTopOverride = 10,
        };
    }

    private static void AddTooltips(List<StyleRule> rules)
    {
        var panel = DeadSpaceStyleBoxes.Holo(
            DeadSpaceStylePalette.SurfacePopup,
            DeadSpaceStylePalette.BorderControl,
            horizontalMargin: 8,
            verticalMargin: 5);

        rules.AddRange(
        [
            E<Tooltip>().Panel(panel),
            E<PanelContainer>().Class(StyleClass.TooltipPanel).Panel(panel).Modulate(Color.White),
            E<PanelContainer>().Class(ExamineSystem.StyleClassEntityTooltip).Panel(panel),
        ]);
    }

    private static void AddTopBar(List<StyleRule> rules)
    {
        // The stock boxes of the outermost buttons have one-sided margins, which push their icons off centre.
        var box = new StyleBoxFlat(Color.White);
        foreach (var side in new[] { StyleClass.ButtonOpenLeft, StyleClass.ButtonOpenRight, StyleClass.ButtonSquare })
        {
            rules.Add(E<MenuButton>().Class(side).Box(box));
        }
    }

    private static void AddGuidebook(List<StyleRule> rules)
    {
        // Lighter than the window behind it; the headings inside blend into the card and light up on hover.
        var card = DeadSpaceStyleBoxes.Holo(
            DeadSpaceStylePalette.SurfaceHeader,
            DeadSpaceStylePalette.BorderControl,
            horizontalMargin: 10,
            verticalMargin: 10);
        var heading = DeadSpaceStyleBoxes.Flat(Color.Transparent);
        var headingHover = DeadSpaceStyleBoxes.Flat(DeadSpaceStylePalette.ControlHover);

        rules.AddRange(
        [
            E<PanelContainer>().Class(DeadSpaceStyleClass.Surface).Class(StyleClassGuideCard).Panel(card),
            E<CollapsibleHeading>().PseudoNormal().Box(heading).Modulate(Color.White),
            E<CollapsibleHeading>().PseudoHovered().Box(headingHover).Modulate(Color.White),
            E<CollapsibleHeading>().PseudoPressed().Box(heading).Modulate(Color.White),
        ]);
    }
}
