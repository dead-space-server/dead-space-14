// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.CCCCVars;
using Content.Shared.DeadSpace.RoundEnd.Credits;
using Content.Shared.GameTicking;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.RoundEnd.Credits;

public sealed partial class RoundEndCreditsOverlay
{
    private static readonly Color SpotlightAccent = Color.FromHex("#ffc494");
    private static readonly Color SpotlightSurface = Color.FromHex("#251e25");
    private static readonly Color SpotlightBackgroundTint = Color.FromHex("#9299ad");

    private bool IsSpotlight => _style == CCCCVars.RoundEndCreditsSpotlight;

    private PanelContainer MakeSpotlightPanel(Control body, Color accent, float padding)
    {
        var box = new StyleBoxFlat
        {
            BackgroundColor = SpotlightSurface,
            BorderColor = accent.WithAlpha(0.65f),
            BorderThickness = new Thickness(1, 2, 1, 1),
        };
        box.SetContentMarginOverride(StyleBox.Margin.All, padding);

        var panel = new PanelContainer
        {
            HorizontalExpand = body.HorizontalExpand,
            MouseFilter = MouseFilterMode.Ignore,
            PanelOverride = box,
        };
        panel.AddChild(body);
        return panel;
    }

    private Control MakeSpotlightOpening(RoundEndCreditsOutcome outcome)
    {
        var section = PresentationColumn(18);
        section.VerticalExpand = true;
        section.VerticalAlignment = VAlignment.Center;
        var (headline, color) = GetHeadline(outcome);
        var titleSize = Math.Clamp((int) (Math.Min(Size.X * 0.82f, 1250f) / Math.Max(1, headline.Length) * 1.15f), 24, 58);
        var verdict = MakeLabel(headline, titleSize, color, BoldFont);
        verdict.ClipText = true;
        section.AddChild(verdict);
        if (GetHeadlineSubtitle(outcome) is { } subtitle)
            section.AddChild(MakeLabel(subtitle, 21, TextColor));

        var metrics = MakeCrewMetrics(outcome);
        metrics.HorizontalExpand = false;
        metrics.HorizontalAlignment = HAlignment.Center;
        metrics.MinWidth = Math.Min(700, Size.X * 0.7f);
        section.AddChild(metrics);
        return section;
    }

    private Control MakeFeaturedPlayer(
        RoundEndCreditsMvp mvp,
        RoundEndMessageEvent.RoundEndPlayerInfo player,
        bool hostile)
    {
        var accent = hostile ? Blood : SpotlightAccent;
        var feature = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 52,
            HorizontalExpand = true,
            VerticalExpand = true,
            VerticalAlignment = VAlignment.Center,
            MouseFilter = MouseFilterMode.Ignore,
        };
        var size = Math.Clamp(Math.Min(Size.X * 0.30f, Size.Y * 0.42f), 120f, 410f);
        var portrait = MakeDoll(player.DollData, size, size / 38f, spin: true, framed: accent,
            dead: GetStatus(mvp.Player) == RoundEndCreditsPlayerStatus.Dead);
        if (portrait != null)
            feature.AddChild(portrait);

        var copy = PresentationColumn(14);
        copy.VerticalAlignment = VAlignment.Center;
        var name = MakeLabel(GetDisplayName(player), 52, TextColor, BoldFont, center: false);
        name.ClipText = true;
        copy.AddChild(name);
        copy.AddChild(MakeLabel($"{GetJobText(player)}   ·   {GetCkeyText(player)}", 17, DimColor, center: false));
        copy.AddChild(MakeLabel(Loc.GetString($"round-end-credits-stat-{mvp.Reason.ToString().ToLowerInvariant()}",
            ("value", (int) MathF.Round(mvp.Value))), 26, accent, BoldFont, center: false));
        copy.AddChild(MakeQuote(player.ManifestQuote));
        feature.AddChild(copy);

        if (mvp.Showcase == RoundEndCreditsShowcase.Architect && !_architectShown)
            PrepareArchitectShowcase(feature, GetDisplayName(player));

        return feature;
    }

    private Control MakeSpotlightLineup(int[] group)
    {
        var lineup = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 18,
            HorizontalExpand = true,
            VerticalExpand = true,
            VerticalAlignment = VAlignment.Center,
        };
        foreach (var index in group)
        {
            var info = _round.AllPlayersEndInfo[index];
            var accent = info.Antag ? Blood : SpotlightAccent;
            var card = PresentationColumn(9);
            var size = Math.Clamp(Size.X * 0.12f, 80f, 220f);
            if (MakeDoll(info.DollData, size, size / 46f, false, accent,
                GetStatus(index) == RoundEndCreditsPlayerStatus.Dead) is { } portrait)
            {
                card.AddChild(portrait);
            }

            var name = MakeLabel(GetDisplayName(info), 22, TextColor, BoldFont);
            name.ClipText = true;
            card.AddChild(name);
            card.AddChild(MakeLabel(GetJobText(info), 14, DimColor));
            card.AddChild(MakeLabel(GetStatusText(index, info), 14, GetStatusColor(index, info)));
            lineup.AddChild(MakeSpotlightPanel(card, accent, 12));
        }
        return lineup;
    }

    private Control MakeAntagPage(int index)
    {
        return MakePresentationScroll(MakeAntagCard(index, _round.AllPlayersEndInfo[index]));
    }

    private ScrollContainer MakePresentationScroll(Control content)
    {
        var scroll = new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            HScrollEnabled = false,
        };
        scroll.AddChild(content);
        _presentationScroll = scroll;
        return scroll;
    }

    private Control MakeCrewMetrics(RoundEndCreditsOutcome outcome)
    {
        var metrics = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 8,
            HorizontalExpand = true,
        };
        metrics.AddChild(MakeCrewMetric("round-end-credits-metric-escaped", outcome.CrewEscaped, Victory));
        metrics.AddChild(MakeCrewMetric("round-end-credits-metric-station", outcome.CrewAlive, Cyan));
        metrics.AddChild(MakeCrewMetric("round-end-credits-metric-dead", outcome.CrewDead, Blood));
        return metrics;
    }

    private Control MakeCrewMetric(string label, int value, Color color)
    {
        var box = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 3,
            HorizontalExpand = true,
        };
        box.AddChild(MakeLabel(value.ToString(), 32, color, BoldFont));
        box.AddChild(MakeLabel(Loc.GetString(label), 13, TextColor));
        return MakeSpotlightPanel(box, color, 8);
    }
}
