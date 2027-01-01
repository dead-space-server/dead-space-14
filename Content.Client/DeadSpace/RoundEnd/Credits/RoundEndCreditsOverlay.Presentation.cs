// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.DeadSpace.RoundEnd.Credits;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.DeadSpace.RoundEnd.Credits;

public sealed partial class RoundEndCreditsOverlay
{
    private sealed record CreditsPage(string Title, float Weight, Func<Control> Create);

    private readonly List<CreditsPage> _pages = new();
    private BoxContainer? _presentation;
    private LayoutContainer? _stage;
    private Control? _currentPage;
    private ScrollContainer? _presentationScroll;
    private CreditsProgressBar? _presentationProgress;
    private Label? _pageCounter;
    private int _pageIndex = -1;
    private int _pageDollStart;
    private Vector2 _pageViewport;
    private float _pageWeight;

    private void BuildPresentation(RoundEndCreditsStartEvent credits)
    {
        var cast = Enumerable.Range(0, _round.AllPlayersEndInfo.Length)
            .Where(i => !RoundEndCreditsCast.IsHiddenGhostRole(_round.AllPlayersEndInfo[i]))
            .OrderBy(i => IsPureObserver(_round.AllPlayersEndInfo[i]))
            .ThenBy(i => GetJobText(_round.AllPlayersEndInfo[i]), StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(i => GetDisplayName(_round.AllPlayersEndInfo[i]), StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
        var antags = cast.Where(i => _round.AllPlayersEndInfo[i] is { Antag: true, ShowInAntagManifest: true })
            .OrderByDescending(i => _round.AllPlayersEndInfo[i].ManifestKills).ToArray();

        BuildSpotlightPages(credits, cast, antags);

        _pageWeight = _pages.Sum(page => page.Weight);
        _presentation = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 18,
            MouseFilter = MouseFilterMode.Ignore,
            Visible = false,
        };
        _stage = new LayoutContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            RectClipContent = true,
            MouseFilter = MouseFilterMode.Ignore,
        };

        _presentation.AddChild(MakeSpotlightHeader());
        _presentation.AddChild(_stage);
        _presentation.AddChild(MakePresentationFooter());
        AddLayer(_presentation);
        SetAnchorPreset(_presentation, LayoutPreset.Center);
        SetGrowHorizontal(_presentation, GrowDirection.Both);
        SetGrowVertical(_presentation, GrowDirection.Both);
    }

    private void BuildSpotlightPages(RoundEndCreditsStartEvent credits, int[] cast, int[] antags)
    {
        _pages.Add(new CreditsPage("round-end-credits-section-outcome", 1.6f,
            () => MakeSpotlightOpening(credits.Outcome)));
        AddMvpPage(credits.Mvp, false);
        AddMvpPage(credits.AntagMvp, true);

        foreach (var index in antags)
        {
            _pages.Add(new CreditsPage("round-end-credits-section-antags", 1.2f,
                () => MakeAntagPage(index)));
        }

        AddAwardPages(credits);
        foreach (var group in cast.Chunk(4))
        {
            _pages.Add(new CreditsPage("round-end-credits-section-cast", 1.3f,
                () => MakeSpotlightLineup(group)));
        }

        if (Festive)
        {
            _pages.Add(new CreditsPage("new-year-credits-ending", 1.3f, () =>
            {
                var closing = PresentationColumn(16);
                closing.VerticalAlignment = VAlignment.Center;
                closing.AddChild(MakeLabel(Loc.GetString("new-year-credits-thanks"), 27, Gold, BoldFont));
                closing.AddChild(MakeLabel(Loc.GetString("new-year-credits-signature"), 18, Cyan));
                return closing;
            }));
        }
        else
        {
            _pages.Add(new CreditsPage("round-end-credits-outro-title", 0.8f,
                () => MakeLabel(Loc.GetString("round-end-credits-outro-thanks"), 40, TextColor, BoldFont)));
        }
    }

    private void AddMvpPage(RoundEndCreditsMvp? award, bool hostile)
    {
        if (award is not { } mvp || !TryGetPlayer(mvp.Player, out var player))
            return;

        var title = hostile ? "round-end-credits-antag-mvp-title" : "round-end-credits-mvp-title";
        _pages.Add(new CreditsPage(title, 1.5f,
            () => MakeFeaturedPlayer(mvp, player, hostile)));
    }

    private void AddAwardPages(RoundEndCreditsStartEvent credits)
    {
        AddAwardChunks(credits.Honors, "round-end-credits-section-honors", Gold);
        AddAwardChunks(credits.Nominations, "round-end-credits-section-nominations", Partial);

        if (credits.Votes.Count > 0)
        {
            _pages.Add(new CreditsPage("round-end-credits-section-votes", 1.3f, () =>
            {
                var list = PresentationColumn(10);
                AddVotes(list, heading: false);
                return list;
            }));
        }

        if (_arena != null)
        {
            _pages.Add(new CreditsPage("round-end-credits-section-arena", 1.3f, () =>
            {
                var list = PresentationColumn(9);
                AddArena(list);
                return list;
            }));
        }

        void AddAwardChunks(List<RoundEndCreditsAward> source, string title, Color color)
        {
            foreach (var chunk in source.Chunk(4))
            {
                _pages.Add(new CreditsPage(title, 1.2f, () =>
                {
                    var list = PresentationColumn(10);
                    AddAwards(list, Loc.GetString(title), color,
                        chunk.Select(a => (a.Prototype, a.Player, a.Value)), heading: false);
                    return list;
                }));
            }
        }
    }

    private Control MakeSpotlightHeader()
    {
        var caption = Festive ? Loc.GetString("new-year-credits-studio") + "  ·  " + FormatRound() : FormatRound();
        var header = MakeLabel(caption, 16, Festive ? Gold : SpotlightAccent, BoldFont);
        header.ClipText = true;
        return header;
    }

    private string FormatRound()
    {
        return string.IsNullOrWhiteSpace(_round.GamemodeTitle)
            ? Loc.GetString("round-end-credits-round-no-mode", ("roundId", _round.RoundId))
            : Loc.GetString("round-end-credits-round", ("roundId", _round.RoundId), ("gamemode", _round.GamemodeTitle));
    }

    private Control MakePresentationFooter()
    {
        var footer = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 14,
            HorizontalAlignment = HAlignment.Center,
        };
        _presentationProgress = new CreditsProgressBar
        {
            MinWidth = 210,
            MinHeight = 3,
            VerticalAlignment = VAlignment.Center,
            FillColor = SpotlightAccent,
        };

        footer.AddChild(_presentationProgress);
        _pageCounter = MakeLabel(string.Empty, 13, TextColor, BoldFont);
        _pageCounter.HorizontalExpand = false;
        _pageCounter.VerticalAlignment = VAlignment.Center;
        footer.AddChild(_pageCounter);

        return footer;
    }

    private void UpdatePresentation(float time)
    {
        if (_presentation == null || _stage == null || _credits == null)
            return;

        _presentation.Visible = true;
        _presentation.SetSize = new Vector2(
            Math.Min(Size.X * 0.88f, 1250f),
            Math.Min(Size.Y * 0.75f, 690f));

        var progress = Math.Clamp(time / Math.Max(1f, _credits.ContentDuration), 0f, 1f);
        var remaining = progress * _pageWeight;
        var index = 0;
        while (index < _pages.Count - 1 && remaining >= _pages[index].Weight)
            remaining -= _pages[index++].Weight;

        if (index != _pageIndex || _pageViewport != Size)
        {
            _pageViewport = Size;
            ShowPresentationPage(index);
        }

        var local = Math.Clamp(remaining / _pages[index].Weight, 0f, 1f);
        if (_currentPage != null)
        {
            var enter = Math.Clamp(local / 0.14f, 0f, 1f);
            enter = enter * enter * (3f - 2f * enter);
            _currentPage.Modulate = Color.White.WithAlpha(enter);
            var shift = (1f - enter) * ((index % 2 == 0) ? 80f : -80f);
            SetMarginLeft(_currentPage, shift);
            SetMarginRight(_currentPage, shift);
        }

        if (_presentationProgress != null)
            _presentationProgress.Value = progress;
    }

    private void ShowPresentationPage(int index)
    {
        if (_stage == null)
            return;

        if (_currentPage != null)
        {
            _currentPage.Orphan();
            for (var i = _pageDollStart; i < _dolls.Count; i++)
                _dolls[i].Release();
            _dolls.RemoveRange(_pageDollStart, _dolls.Count - _pageDollStart);
        }

        var page = _pages[index];
        _pageDollStart = _dolls.Count;
        _presentationScroll = null;
        var content = PresentationColumn(20);
        content.AddChild(MakeLabel(Loc.GetString(page.Title).ToUpperInvariant(), 21,
            SpotlightAccent, BoldFont));
        content.AddChild(page.Create());
        _currentPage = content;
        _stage.AddChild(_currentPage);
        SetAnchorPreset(_currentPage, LayoutPreset.Wide);
        _pageIndex = index;

        if (_pageCounter != null)
            _pageCounter.Text = $"{index + 1:00} / {_pages.Count:00}";
    }

    private static BoxContainer PresentationColumn(int separation)
    {
        return new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = separation,
            HorizontalExpand = true,
            MouseFilter = MouseFilterMode.Ignore,
        };
    }
}
