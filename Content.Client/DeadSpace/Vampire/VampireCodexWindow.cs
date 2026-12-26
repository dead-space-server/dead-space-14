// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.Actions.Components;
using Content.Shared.DeadSpace.Vampire;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Client.UserInterface.RichText;
using Robust.Shared.Input;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Vampire;

public sealed partial class VampireCodexWindow : BaseWindow
{
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IResourceCache _resources = default!;
    [Dependency] private IComponentFactory _components = default!;

    private static readonly Color Gold = Color.FromHex("#c9ae80");
    private static readonly Color Paper = Color.FromHex("#e0d4bc");
    private static readonly Color Ash = Color.FromHex("#aa9981");
    private static readonly Color Ready = Color.FromHex("#afba88");
    private static readonly Color Passive = Color.FromHex("#93a8c1");
    private static readonly Vector2 CodexMinimum = new(796, 640);
    private static readonly Vector2 CodexDefault = new(980, 730);
    private const float ClanPickerHeight = 710;
    private static readonly Vector2 TreeCardSize = new(212, 206);
    private static readonly Vector2 TreeSpacing = new(44, 18);
    private readonly VectorFont _displayFont;
    private readonly VectorFont _sectionFont;
    private readonly StyleBoxTexture _ironTab;
    private readonly StyleBoxTexture _bloodTab;
    private readonly StyleBoxTexture _neutralCover;
    private readonly PanelContainer _cover;
    private readonly BoxContainer _frontispiece;
    private readonly BoxContainer _page;
    private readonly BoxContainer _book;
    private readonly BoxContainer _footer;
    private readonly ScrollContainer _scroll;
    private readonly Label _chapter;
    private readonly Label _intro;
    private readonly Label _blood;
    private readonly Label _insight;
    private readonly BoxContainer _supplies;
    private readonly TextureRect _inscription;
    private readonly TextureRect _clanBackdrop;
    private readonly TextureRect _bookBackdrop;
    private VampireCodexState? _state;
    private string? _selectedClan;
    private VampireBranch? _branch;
    private ProtoId<VampireLessonPrototype>? _selection;
    private GrimoireTreeScroll? _treeScroll;
    private BookTheme? _bookTheme;

    public event Action<ProtoId<VampireClanPrototype>>? Choose;
    public event Action<ProtoId<VampireLessonPrototype>>? Learn;

    public VampireCodexWindow()
    {
        IoCManager.InjectDependencies(this);
        MouseFilter = MouseFilterMode.Stop;
        MinSize = CodexMinimum;
        SetSize = CodexDefault;
        var display = _resources.GetResource<FontResource>("/Fonts/CormorantSC/CormorantSC-Bold.ttf");
        _displayFont = new VectorFont(display, 36);
        _sectionFont = new VectorFont(display, 23);
        _ironTab = Surface("iron_tab", 7);
        _bloodTab = Surface("blood_tab", 7);

        _neutralCover = Surface("cover", 19);
        _cover = Panel(_neutralCover);
        _clanBackdrop = Backdrop("abbey", 7, Color.White);
        _bookBackdrop = Backdrop("book_backdrop", 7, Color.White);
        _bookBackdrop.Visible = false;
        _cover.AddChild(_clanBackdrop);
        _cover.AddChild(_bookBackdrop);
        var content = Column(12);
        content.Margin = new Thickness(20, 12, 20, 17);
        _cover.AddChild(content);
        AddChild(_cover);

        _frontispiece = Column(0);
        _chapter = Heading(Loc.GetString("vampire-codex-title"), Gold, _displayFont);
        _chapter.Align = Label.AlignMode.Center;
        _intro = new Label { FontColorOverride = Ash, Align = Label.AlignMode.Center };
        _supplies = Row(14);
        _supplies.HorizontalAlignment = HAlignment.Center;
        _supplies.AddChild(Supply("reserve", out _blood));
        var study = Supply("study", out _insight);
        study.ToolTip = Loc.GetString("vampire-codex-study-help");
        _supplies.AddChild(study);
        _inscription = Artwork("memento_mori", 264, 29);
        _frontispiece.AddChild(_chapter);
        _frontispiece.AddChild(_inscription);
        _frontispiece.AddChild(_intro);
        _frontispiece.AddChild(_supplies);
        var header = new Control();
        header.AddChild(_frontispiece);
        var close = BookButton("×", selected: false);
        close.HorizontalAlignment = HAlignment.Right;
        close.VerticalAlignment = VAlignment.Top;
        close.OnPressed += _ => Close();
        header.AddChild(close);
        content.AddChild(header);

        _scroll = new ScrollContainer { HScrollEnabled = false, VerticalExpand = true };
        WarmScrollbars(_scroll);
        _page = Column(7);
        _scroll.AddChild(_page);
        content.AddChild(_scroll);
        _book = Column(0);
        _book.VerticalExpand = true;
        content.AddChild(_book);
        _footer = Column(0);
        content.AddChild(_footer);
    }

    protected override DragMode GetDragModeFor(Vector2 position)
    {
        const float resizeGrip = 6;
        if (Resizable)
        {
            var edge = DragMode.None;
            if (position.X < resizeGrip)
                edge |= DragMode.Left;
            else if (position.X > Width - resizeGrip)
                edge |= DragMode.Right;

            if (position.Y < resizeGrip)
                edge |= DragMode.Top;
            else if (position.Y > Height - resizeGrip)
                edge |= DragMode.Bottom;

            if (edge != DragMode.None)
                return edge;
        }

        return position.Y <= _frontispiece.Height + 12 ? DragMode.Move : DragMode.None;
    }

    public void Present(VampireCodexState state)
    {
        var previous = _state;
        _state = state;
        var changedMode = previous == null || previous.Clan.HasValue != state.Clan.HasValue;
        if (changedMode)
            FitInitialSize();

        var clan = state.Clan is { } clanId ? _prototypes.Index(clanId) : null;
        _chapter.Text = clan == null ? Loc.GetString("vampire-codex-choose-title") : Loc.GetString(clan.Name);

        _intro.Visible = clan == null;
        _intro.Text = Loc.GetString("vampire-codex-choose-intro");
        _inscription.Texture = MenuTexture(clan == null ? "memento_mori" : "ars_sanguinis");
        _supplies.Visible = clan != null;
        _blood.Text = Loc.GetString("vampire-codex-blood-stat", ("blood", state.Blood), ("capacity", state.Capacity));
        _insight.Text = Loc.GetString("vampire-codex-insight-stat", ("study", state.Insight));
        if (previous != null && previous.Clan == state.Clan && previous.Insight == state.Insight &&
            previous.Fledgling == state.Fledgling && previous.Bound == state.Bound && previous.Learned.SequenceEqual(state.Learned) &&
            previous.ClanThralls == state.ClanThralls && previous.ClanFollowers == state.ClanFollowers &&
            previous.PersonalThralls == state.PersonalThralls &&
            previous.Honk == state.Honk && previous.ClaimedClans.SequenceEqual(state.ClaimedClans))
            return;

        Rebuild();
        if (changedMode && IsOpen)
        {
            Measure(Vector2Helpers.Infinity);
            RecenterWindow(new Vector2(0.5f));
        }
    }

    protected override void Opened()
    {
        base.Opened();
        FitInitialSize();
        Measure(Vector2Helpers.Infinity);
    }

    private void FitInitialSize()
    {
        var picker = _state is { Clan: null };
        var preferred = picker ? new Vector2(CodexMinimum.X, ClanPickerHeight) : CodexDefault;
        var available = Parent is { Width: > 0, Height: > 0 } parent
            ? Vector2.Max(Vector2.Zero, parent.Size - new Vector2(24))
            : preferred;
        MinSize = Vector2.Min(CodexMinimum, available);
        SetSize = Vector2.Min(preferred, available);
    }

    internal void SelectBranch(VampireBranch branch, ProtoId<VampireLessonPrototype>? selection = null)
    {
        _branch = branch;
        _selection = selection;
        _treeScroll = null;
        Rebuild();
    }

    private void Rebuild()
    {
        if (_treeScroll is { Parent: { } treeParent } treeScroll)
            treeParent.RemoveChild(treeScroll);
        _page.RemoveAllChildren();
        _book.RemoveAllChildren();
        _footer.RemoveAllChildren();
        _footer.Visible = false;
        if (_state is not { } state)
            return;

        _scroll.Visible = state.Clan == null;
        _book.Visible = !_scroll.Visible;
        _clanBackdrop.Visible = _scroll.Visible;
        _bookBackdrop.Visible = _book.Visible;
        if (state.Clan is not { } clanId)
        {
            _cover.PanelOverride = _neutralCover;
            _chapter.FontColorOverride = Gold;
            ShowClans(state);
            return;
        }

        var clan = _prototypes.Index(clanId);
        if (_bookTheme is not { } theme || theme.Clan != clan.Clan)
            _bookTheme = theme = CreateBookTheme(clan.Clan);

        _cover.PanelOverride = theme.Cover;
        _bookBackdrop.Texture = theme.Background;
        _chapter.FontColorOverride = theme.Title;
        ShowTree(state, clan, theme);
    }

    private void ShowClans(VampireCodexState state)
    {
        var clans = _prototypes.EnumeratePrototypes<VampireClanPrototype>().OrderBy(clan => clan.Clan).ToArray();
        var cards = Row(13);
        cards.HorizontalAlignment = HAlignment.Center;
        foreach (var clan in clans)
        {
            var claimed = state.ClaimedClans.Contains(clan.Clan);
            var selected = !claimed && _selectedClan == clan.ID;
            var motif = clan.Clan.ToString().ToLowerInvariant();
            var accent = clan.Clan switch
            {
                VampireClan.Nosferatu => Color.FromHex("#bcc9a4"),
                VampireClan.Brujah => Color.FromHex("#e9b97f"),
                _ => Color.FromHex("#ccb9e4"),
            };
            var banner = new ClanBanner(MenuTexture($"{motif}_frontispiece"), accent, selected)
            {
                MinWidth = 232,
                MaxWidth = 232,
                Disabled = claimed,
                StyleBoxOverride = new StyleBoxFlat { BackgroundColor = Color.Transparent },
            };
            var card = Column(4);
            card.MouseFilter = MouseFilterMode.Ignore;
            card.Margin = new Thickness(14, 8, 14, 9);
            card.AddChild(Artwork($"{motif}_seal", 170, 109));
            var title = Heading(Loc.GetString(clan.Name), selected ? Paper : accent, _sectionFont);
            title.Align = Label.AlignMode.Center;
            card.AddChild(title);
            card.AddChild(Artwork($"{motif}_motto", 172, 23));
            card.AddChild(new Label
            {
                Text = Loc.GetString(clan.Difficulty),
                Align = Label.AlignMode.Center,
                FontColorOverride = accent,
                MouseFilter = MouseFilterMode.Ignore,
            });
            var summary = Paragraph(Loc.GetString(clan.Summary));
            summary.VerticalAlignment = VAlignment.Top;
            summary.LineHeightScale = 0.9f;
            summary.Margin = new Thickness(8, 4);
            var synopsis = new PanelContainer
            {
                VerticalExpand = true,
                MouseFilter = MouseFilterMode.Ignore,
                PanelOverride = new StyleBoxFlat
                {
                    BackgroundColor = Color.FromHex("#151418f5"),
                    BorderColor = accent.WithAlpha(0.31f),
                    BorderThickness = new Thickness(0, 1, 0, 1),
                },
            };
            synopsis.AddChild(summary);
            card.AddChild(synopsis);
            var signature = Row(7);
            signature.HorizontalAlignment = HAlignment.Center;
            signature.MouseFilter = MouseFilterMode.Ignore;
            foreach (var lesson in SignatureLessons(clan.Clan))
            {
                if (TryLessonIcon(lesson) is not { } texture)
                    continue;

                var spell = new Control { MinSize = new Vector2(40, 36), ToolTip = LessonName(lesson), MouseFilter = MouseFilterMode.Pass };
                spell.AddChild(Artwork($"{motif}_discipline", 40, 36));
                var glyph = Icon(texture, 28);
                glyph.HorizontalAlignment = HAlignment.Center;
                glyph.VerticalAlignment = VAlignment.Center;
                spell.AddChild(glyph);
                signature.AddChild(spell);
            }
            card.AddChild(signature);
            var choice = Panel(selected ? _bloodTab : _ironTab);
            choice.MouseFilter = MouseFilterMode.Ignore;
            choice.AddChild(new Label
            {
                Text = Loc.GetString(claimed ? "vampire-clan-claimed" : selected ? "vampire-codex-selected" : "vampire-codex-select"),
                Align = Label.AlignMode.Center,
                Margin = new Thickness(6, 5),
                MouseFilter = MouseFilterMode.Ignore,
                FontColorOverride = claimed ? Ash : accent,
            });
            card.AddChild(choice);
            banner.OnPressed += _ =>
            {
                _selectedClan = clan.ID;
                Rebuild();
            };
            banner.AddChild(card);
            cards.AddChild(banner);
        }
        _page.AddChild(cards);

        var selectedClan = clans.FirstOrDefault(clan => clan.ID == _selectedClan && !state.ClaimedClans.Contains(clan.Clan));
        var confirm = BookButton(Loc.GetString("vampire-codex-confirm"), selected: true);
        confirm.HorizontalAlignment = HAlignment.Center;
        confirm.MinWidth = 220;
        confirm.Disabled = selectedClan == null;
        if (selectedClan != null)
            confirm.OnPressed += _ => Choose?.Invoke(selectedClan.ID);
        _footer.AddChild(Artwork("header_band", 264, 16));
        _footer.AddChild(confirm);
        _footer.Visible = true;
    }

    private IEnumerable<VampireLessonPrototype> SignatureLessons(VampireClan clan) =>
        _prototypes.EnumeratePrototypes<VampireLessonPrototype>()
            .Where(lesson => lesson.Clan == clan && lesson.Action.HasValue)
            .OrderBy(lesson => lesson.Price)
            .ThenBy(lesson => lesson.ID)
            .Take(3);

    private void ShowTree(VampireCodexState state, VampireClanPrototype clan, BookTheme theme)
    {
        var lessons = _prototypes.EnumeratePrototypes<VampireLessonPrototype>()
            .Where(item => state.Honk || item.Branch != VampireBranch.Honk)
            .Where(item => item.Clan == null || item.Clan == clan.Clan)
            .OrderBy(item => item.Price)
            .ThenBy(item => item.ID)
            .ToArray();

        var branches = lessons.Select(lesson => lesson.Branch).Distinct().OrderBy(branch => branch).ToArray();
        if (branches.Length == 0)
            return;
        if (_branch is null || !branches.Contains(_branch.Value))
        {
            _treeScroll = null;
            var defaultBranch = state.Fledgling ? VampireBranch.Vitality : VampireBranch.Dominion;
            _branch = branches.Contains(defaultBranch) ? defaultBranch : branches[0];
        }

        var spread = Row(9);
        spread.VerticalExpand = true;
        var index = Panel(theme.Page);
        index.MinWidth = 151;
        var tabs = Column(5);
        tabs.Margin = new Thickness(9, 10);
        foreach (var branch in branches)
        {
            var branchIcon = lessons.FirstOrDefault(lesson => lesson.Branch == branch && lesson.Action.HasValue);
            var tab = BookButton(Loc.GetString($"vampire-branch-{branch.ToString().ToLowerInvariant()}"), _branch == branch,
                branchIcon == null ? null : TryLessonIcon(branchIcon), theme);
            tab.OnPressed += _ => SelectBranch(branch);
            tabs.AddChild(tab);
        }
        var phrase = Artwork("scientia", 129, 22);
        phrase.VerticalAlignment = VAlignment.Bottom;
        phrase.VerticalExpand = true;
        tabs.AddChild(phrase);
        index.AddChild(tabs);
        spread.AddChild(index);

        var leaf = Column(6);
        leaf.HorizontalExpand = true;
        var retinue = Panel(theme.Page);
        var retinueText = Paragraph(Loc.GetString("vampire-tree-retinue", ("personal", state.PersonalThralls),
            ("thralls", state.ClanThralls), ("followers", state.ClanFollowers)));
        retinueText.Margin = new Thickness(11, 6);
        retinue.AddChild(retinueText);
        leaf.AddChild(retinue);
        var sheet = Panel(theme.Page);
        sheet.VerticalExpand = true;
        sheet.AddChild(Backdrop($"Pages/{_branch.Value.ToString().ToLowerInvariant()}", 6, theme.PageTint));

        var nodes = lessons.Where(item => item.Branch == _branch).ToArray();
        var nodeIds = nodes.Select(node => node.ID).ToHashSet();
        var children = new Dictionary<string, List<VampireLessonPrototype>>();
        foreach (var node in nodes)
        {
            if (node.Requires is not { } requirement || !nodeIds.Contains(requirement.Id))
                continue;

            if (!children.TryGetValue(requirement.Id, out var links))
            {
                links = [];
                children.Add(requirement.Id, links);
            }
            links.Add(node);
        }
        var roots = nodes.Where(node => node.Requires is not { } requirement || !nodeIds.Contains(requirement.Id));
        var focus = nodes.FirstOrDefault(item => item.ID == _selection?.Id);
        var selected = focus ?? nodes[0];
        _selection = selected.ID;
        var details = Column(0);
        details.AddChild(BuildDetails(selected, state, theme));
        if (_treeScroll == null)
        {
            _treeScroll = new GrimoireTreeScroll(focus != null) { MinHeight = 166, Margin = new Thickness(6) };
            WarmScrollbars(_treeScroll);
        }
        var viewport = _treeScroll;
        viewport.SetGraphFactory(BuildGraph);
        sheet.AddChild(viewport);
        leaf.AddChild(sheet);
        if (_branch == VampireBranch.Dominion)
        {
            var rite = Panel(theme.Page);
            var instructions = Column(1);
            instructions.Margin = new Thickness(9, 4);
            instructions.AddChild(Heading(Loc.GetString("vampire-dominion-binding-title"), theme.Title, _sectionFont));
            instructions.AddChild(Paragraph(Loc.GetString("vampire-dominion-guide", ("count", state.Bound))));
            rite.AddChild(instructions);
            leaf.AddChild(rite);
        }
        leaf.AddChild(details);
        spread.AddChild(leaf);
        _book.AddChild(spread);

        GrimoireGraph BuildGraph(float zoom)
        {
            var graph = new GrimoireGraph(theme.Title, theme.Edge, zoom) { MouseFilter = MouseFilterMode.Ignore };
            var buttons = new Dictionary<string, GrimoireButton>();
            var depth = 0;
            var row = 0;
            foreach (var root in roots)
                PlaceTreeNode(root, 0);

            graph.MinSize = new Vector2(depth * (TreeCardSize.X + TreeSpacing.X) - TreeSpacing.X + 24,
                row * (TreeCardSize.Y + TreeSpacing.Y) - TreeSpacing.Y + 24) * zoom;
            return graph;

            Vector2 PlaceTreeNode(VampireLessonPrototype lesson, int column)
            {
                depth = Math.Max(depth, column + 1);
                var descendants = children.TryGetValue(lesson.ID, out var links)
                    ? links.Select(child => PlaceTreeNode(child, column + 1)).ToArray()
                    : [];
                var y = descendants.Length == 0 ? 12 + row++ * (TreeCardSize.Y + TreeSpacing.Y)
                    : (descendants[0].Y + descendants[^1].Y) / 2;
                var at = new Vector2(12 + column * (TreeCardSize.X + TreeSpacing.X), y);
                var card = BuildNode(lesson, state, theme, zoom, viewport);
                graph.AddChild(card);
                LayoutContainer.SetPosition(card, at * zoom);
                if (lesson.ID == focus?.ID)
                    graph.FocusPosition = at * zoom;

                foreach (var target in descendants)
                    graph.Connections.Add((at + new Vector2(TreeCardSize.X, TreeCardSize.Y / 2),
                        target + new Vector2(0, TreeCardSize.Y / 2), state.Learned.Contains(lesson.ID)));

                buttons.Add(lesson.ID, card);
                card.OnPressed += _ =>
                {
                    if (_selection is { } previous && buttons.TryGetValue(previous.Id, out var prior))
                        prior.SetSelected(false);
                    _selection = lesson.ID;
                    card.SetSelected(true);
                    details.RemoveAllChildren();
                    details.AddChild(BuildDetails(lesson, state, theme));
                };
                return at;
            }
        }
    }

    private GrimoireButton BuildNode(VampireLessonPrototype lesson, VampireCodexState state, BookTheme theme,
        float zoom, GrimoireTreeScroll viewport)
    {
        var status = GetStatus(lesson, state);
        var kind = lesson.Primordial ? "primordial" : lesson.Passive ? "passive" : lesson.Upgrade ? "upgrade" : "active";
        var accent = lesson.Primordial || status == "known" ? theme.Title : status == "ready" ? Ready : theme.Edge;
        var card = new GrimoireButton(theme.Card, theme.ChosenCard, _selection?.Id == lesson.ID, accent)
            {
                MinSize = TreeCardSize * zoom,
                MaxSize = TreeCardSize * zoom,
                RectClipContent = true,
                Tree = viewport,
                Zoom = zoom,
            };
        var text = Column((int) MathF.Round(3 * zoom));
        text.Margin = new Thickness(11 * zoom, 8 * zoom);
        text.MouseFilter = MouseFilterMode.Ignore;
        text.AddChild(NodeText(Loc.GetString($"vampire-card-kind-{kind}"),
            lesson.Primordial ? theme.Title : lesson.Passive || lesson.Upgrade ? Passive : Ash));
        var title = Row((int) MathF.Round(6 * zoom));
        title.MouseFilter = MouseFilterMode.Ignore;
        if (TryLessonIcon(lesson) is { } icon)
            title.AddChild(Icon(icon, 31 * zoom));
        title.AddChild(NodeText(LessonName(lesson)));
        text.AddChild(title);
        text.AddChild(NodeText(Loc.GetString($"vampire-card-state-{status}", ("price", lesson.Price)),
            status is "known" or "ready" ? accent : Ash));
        if (lesson.Requires is { } requirement)
            text.AddChild(NodeText(Loc.GetString("vampire-card-requires", ("name", LessonName(_prototypes.Index(requirement))))));

        if (lesson.RequiredClanThralls > 0 && lesson.RequiredClanFollowers > 0)
        {
            text.AddChild(NodeText(Loc.GetString("vampire-card-clan-summary", ("thralls", state.ClanThralls),
                ("requiredThralls", lesson.RequiredClanThralls), ("followers", state.ClanFollowers),
                ("requiredFollowers", lesson.RequiredClanFollowers))));
        }
        else if (lesson.RequiredClanThralls > 0)
            text.AddChild(NodeText(Loc.GetString("vampire-card-clan-thralls", ("current", state.ClanThralls), ("required", lesson.RequiredClanThralls))));
        else if (lesson.RequiredClanFollowers > 0)
            text.AddChild(NodeText(Loc.GetString("vampire-card-clan-followers", ("current", state.ClanFollowers), ("required", lesson.RequiredClanFollowers))));
        if (lesson.RequiredPersonalThralls > 0)
            text.AddChild(NodeText(Loc.GetString("vampire-card-own-thralls", ("current", state.PersonalThralls), ("required", lesson.RequiredPersonalThralls))));

        card.AddChild(text);
        return card;

        RichTextLabel NodeText(string value, Color? color = null) => Paragraph(value, color, zoom);
    }

    private Control BuildDetails(VampireLessonPrototype lesson, VampireCodexState state, BookTheme theme)
    {
        var status = GetStatus(lesson, state);
        var sheet = Panel(theme.Card);
        var folio = Column(4);
        folio.Margin = new Thickness(12, 6, 12, 9);
        var heading = Row(8);
        if (TryLessonIcon(lesson) is { } icon)
            heading.AddChild(Icon(icon, 32));
        var name = Heading(LessonName(lesson), theme.Title, _sectionFont);
        name.HorizontalExpand = true;
        name.VerticalAlignment = VAlignment.Center;
        heading.AddChild(name);
        var learn = BookButton(Loc.GetString(status == "ready" ? "vampire-codex-learn" : $"vampire-node-{status}",
            ("price", lesson.Price)), status == "ready", theme: theme);
        learn.VerticalAlignment = VAlignment.Center;
        learn.Disabled = status != "ready";
        learn.OnPressed += _ => Learn?.Invoke(lesson.ID);
        heading.AddChild(learn);
        folio.AddChild(heading);

        var details = Column(4);
        if (lesson.Primordial)
            details.AddChild(Paragraph(Loc.GetString("vampire-lesson-primordial")));
        else if (lesson.Action != null && !lesson.Passive && !lesson.Upgrade)
            details.AddChild(Paragraph(Loc.GetString("vampire-lesson-ordinary")));
        if (lesson.Passive || lesson.Upgrade)
            details.AddChild(Paragraph(Loc.GetString(lesson.Passive ? "vampire-lesson-passive" : "vampire-lesson-upgrade")));
        details.AddChild(Paragraph(lesson.Description is { } description ? Loc.GetString(description) :
            lesson.Action is { } action ? _prototypes.Index(action).Description : string.Empty));

        if (lesson.Requires is { } requirement)
        {
            var previous = _prototypes.Index(requirement);
            details.AddChild(Paragraph(Loc.GetString("vampire-node-requires", ("name", LessonName(previous)))));
        }

        if (lesson.RequiredClanThralls > 0 || lesson.RequiredClanFollowers > 0 || lesson.RequiredPersonalThralls > 0)
            details.AddChild(Paragraph(ClanRequirementText(lesson, state)));

        var scroll = new ScrollContainer { HScrollEnabled = false, MinHeight = 75, MaxHeight = 75 };
        WarmScrollbars(scroll);
        scroll.AddChild(details);
        folio.AddChild(scroll);
        sheet.AddChild(folio);
        return sheet;
    }

    private string LessonName(VampireLessonPrototype lesson) =>
        lesson.Name is { } name ? Loc.GetString(name) :
        lesson.Action is { } action ? _prototypes.Index(action).Name : lesson.ID;

    private static string ClanRequirementText(VampireLessonPrototype lesson, VampireCodexState state)
    {
        var requirements = new List<string>();
        if (lesson.RequiredClanThralls > 0)
            requirements.Add(Loc.GetString("vampire-card-clan-thralls", ("current", state.ClanThralls), ("required", lesson.RequiredClanThralls)));
        if (lesson.RequiredClanFollowers > 0)
            requirements.Add(Loc.GetString("vampire-card-clan-followers", ("current", state.ClanFollowers), ("required", lesson.RequiredClanFollowers)));
        if (lesson.RequiredPersonalThralls > 0)
            requirements.Add(Loc.GetString("vampire-card-own-thralls", ("current", state.PersonalThralls), ("required", lesson.RequiredPersonalThralls)));
        return string.Join("  ·  ", requirements);
    }

    private static string GetStatus(VampireLessonPrototype lesson, VampireCodexState state)
    {
        if (state.Learned.Contains(lesson.ID))
            return "known";
        if (lesson.RequiresCoffin && !state.HasCoffin)
            return "no-coffin";
        if (state.Fledgling && (lesson.ElderOnly || lesson.Primordial))
            return "elder";
        if (lesson.Price == 0)
            return "locked";
        if (lesson.Requires is { } requirement && !state.Learned.Contains(requirement))
            return "locked";
        if (state.ClanThralls < lesson.RequiredClanThralls || state.ClanFollowers < lesson.RequiredClanFollowers ||
            state.PersonalThralls < lesson.RequiredPersonalThralls)
            return "retinue";
        return state.Insight >= lesson.Price ? "ready" : "poor";
    }

    private static BoxContainer Row(int spacing) => new()
    {
        Orientation = BoxContainer.LayoutOrientation.Horizontal,
        SeparationOverride = spacing,
    };

    private static BoxContainer Column(int spacing) => new()
    {
        Orientation = BoxContainer.LayoutOrientation.Vertical,
        SeparationOverride = spacing,
    };

    private static Label Heading(string text, Color color, VectorFont font) => new()
    {
        Text = text,
        FontColorOverride = color,
        FontOverride = font,
    };

    private Texture MenuTexture(string name) =>
        _resources.GetResource<RSIResource>($"/Textures/_DeadSpace/Vampire/Grimoire/{name}.rsi").RSI["art"].Frame0;

    private TextureRect Backdrop(string name, float padding, Color tint) => new()
    {
        Texture = MenuTexture(name),
        Stretch = TextureRect.StretchMode.KeepAspectCovered,
        CanShrink = true,
        RectClipContent = true,
        MouseFilter = MouseFilterMode.Ignore,
        Margin = new Thickness(padding),
        Modulate = tint,
    };

    private static void WarmScrollbars(ScrollContainer container)
    {
        foreach (var bar in container.Children.OfType<ScrollBar>())
            bar.Modulate = Color.FromHex("#c5a27e");
    }

    private TextureRect Artwork(string name, float width, float height) => new()
    {
        Texture = MenuTexture(name),
        MinSize = new Vector2(width, height),
        MaxHeight = height,
        CanShrink = true,
        Stretch = TextureRect.StretchMode.KeepAspectCentered,
        MouseFilter = MouseFilterMode.Ignore,
    };

    private static TextureRect Icon(Texture texture, float size) => new()
    {
        Texture = texture,
        MinSize = new Vector2(size),
        MaxSize = new Vector2(size),
        CanShrink = true,
        Stretch = TextureRect.StretchMode.KeepAspectCentered,
        MouseFilter = MouseFilterMode.Ignore,
    };

    private BoxContainer Supply(string state, out Label amount)
    {
        var supply = Row(4);
        var rsi = _resources.GetResource<RSIResource>("/Textures/_DeadSpace/Vampire/counters.rsi").RSI;
        supply.AddChild(Icon(rsi[state].Frame0, 25));
        amount = new Label { FontColorOverride = Paper, VerticalAlignment = VAlignment.Center };
        supply.AddChild(amount);
        return supply;
    }

    private Texture? TryLessonIcon(VampireLessonPrototype lesson) =>
        lesson.Action is { } action &&
        _prototypes.Index(action).TryGetComponent<ActionComponent>(out var component, _components)
            ? LessonTexture(component.Icon)
            : null;

    private Texture? LessonTexture(SpriteSpecifier? sprite)
    {
        var root = new ResPath("/Textures");
        return sprite switch
        {
            SpriteSpecifier.Rsi rsi => _resources.GetResource<RSIResource>(root / rsi.RsiPath).RSI[rsi.RsiState].Frame0,
            SpriteSpecifier.Texture texture => _resources.GetResource<TextureResource>(root / texture.TexturePath).Texture,
            _ => null,
        };
    }

    private ContainerButton BookButton(string text, bool selected, Texture? icon = null, BookTheme? theme = null)
    {
        var button = new GrimoireButton(theme?.Tab ?? _ironTab, theme?.ChosenTab ?? _bloodTab, selected);
        var content = Row(4);
        content.HorizontalAlignment = icon == null ? HAlignment.Center : HAlignment.Left;
        content.MouseFilter = MouseFilterMode.Ignore;
        content.Margin = new Thickness(9, 6);
        if (icon != null)
            content.AddChild(Icon(icon, 21));
        content.AddChild(new Label
        {
            Text = text,
            VerticalAlignment = VAlignment.Center,
            MouseFilter = MouseFilterMode.Ignore,
            FontColorOverride = selected ? Paper : theme?.Title ?? Gold,
        });
        button.AddChild(content);
        return button;
    }

    private sealed class ClanBanner(Texture texture, Color accent, bool selected) : ContainerButton
    {
        protected override void Draw(DrawingHandleScreen handle)
        {
            var active = selected || DrawMode is DrawModeEnum.Hover or DrawModeEnum.Pressed;
            var tint = Disabled ? Color.FromHex("#919191") : Color.White;
            handle.DrawTextureRect(texture, PixelSizeBox, tint);
            if (!Disabled && active)
            {
                var x = Width * UIScale;
                var y = Height * UIScale;
                var inset = 9 * UIScale;
                handle.DrawLine(new Vector2(inset, 4 * UIScale), new Vector2(x - inset, 4 * UIScale), accent);
                handle.DrawLine(new Vector2(inset, y - 4 * UIScale), new Vector2(x - inset, y - 4 * UIScale), accent);
            }
        }

    }

    private sealed class GrimoireButton : ContainerButton
    {
        public GrimoireTreeScroll? Tree { get; init; }
        public float Zoom { get; init; } = 1;
        private bool _selected;
        private readonly StyleBoxTexture? _resting;
        private readonly StyleBoxTexture _raised;
        private readonly Color? _accent;

        public GrimoireButton(StyleBoxTexture resting, StyleBoxTexture raised, bool selected, Color? accent = null)
        {
            _selected = selected;
            _resting = resting;
            _raised = raised;
            _accent = accent;
            DrawModeChanged();
        }

        public void SetSelected(bool selected)
        {
            _selected = selected;
            DrawModeChanged();
        }

        protected override void DrawModeChanged()
        {
            base.DrawModeChanged();
            if (_resting == null)
                return;

            var active = _selected || DrawMode is DrawModeEnum.Hover or DrawModeEnum.Pressed;
            StyleBoxOverride = DrawMode == DrawModeEnum.Disabled
                ? new StyleBoxTexture(_resting) { Mode = _resting.Mode, Modulate = Color.FromHex("#aaaaaa") }
                : active ? _raised : _resting;
        }

        protected override void Draw(DrawingHandleScreen handle)
        {
            base.Draw(handle);
            if (_accent is { } accent)
                handle.DrawRect(UIBox2.FromDimensions(new Vector2(5, 14) * (UIScale * Zoom), new Vector2(2, 23) * (UIScale * Zoom)), accent);
        }

        protected override void KeyBindDown(GUIBoundKeyEventArgs args)
        {
            if (args.Function == EngineKeyFunctions.UIClick)
                Tree?.BeginPan(args.PointerLocation.Position / UIScale);
            base.KeyBindDown(args);
        }

        protected override void MouseMove(GUIMouseMoveEventArgs args)
        {
            base.MouseMove(args);
            Tree?.MovePan(args.GlobalPosition);
        }

        protected override void KeyBindUp(GUIBoundKeyEventArgs args)
        {
            if (args.Function == EngineKeyFunctions.UIClick && Tree?.EndPan() == true)
            {
                UserInterfaceManager.ControlFocused = null;
                args.Handle();
                return;
            }

            base.KeyBindUp(args);
        }

        protected override void ControlFocusExited()
        {
            base.ControlFocusExited();
            Tree?.EndPan();
        }
    }

    private sealed class GrimoireTreeScroll(bool focusSelection) : ScrollContainer
    {
        private Func<float, GrimoireGraph>? _buildGraph;
        private GrimoireGraph? _graph;
        private float _zoom = 1;
        private bool _focusSelection = focusSelection;
        private Vector2? _pendingScroll;
        private Vector2? _panStart;
        private Vector2 _lastPointer;
        private bool _panning;

        public void SetGraphFactory(Func<float, GrimoireGraph> buildGraph)
        {
            _buildGraph = buildGraph;
            RebuildGraph();
        }

        private void RebuildGraph()
        {
            EndPan();
            if (_graph != null)
                RemoveChild(_graph);
            _graph = _buildGraph!(_zoom);
            AddChild(_graph);
        }

        protected override void MouseWheel(GUIMouseWheelEventArgs args)
        {
            if (_buildGraph == null || args.Delta.Y == 0)
                return;

            args.Handle();
            var zoom = Math.Clamp(_zoom * MathF.Pow(1.2f, args.Delta.Y), 0.55f, 2f);
            if (zoom == _zoom)
                return;

            var pointer = args.RelativePosition;
            _pendingScroll = ((_pendingScroll ?? GetScrollValue()) + pointer) * (zoom / _zoom) - pointer;
            _zoom = zoom;
            RebuildGraph();
        }

        public void BeginPan(Vector2 pointer)
        {
            _panStart = _lastPointer = pointer;
            _panning = false;
        }

        public void MovePan(Vector2 pointer)
        {
            if (_panStart is not { } start || !_panning && Vector2.DistanceSquared(start, pointer) < 25)
                return;

            _panning = true;
            SetScrollValue(GetScrollValue() + _lastPointer - pointer);
            _lastPointer = pointer;
        }

        public bool EndPan()
        {
            var dragged = _panning;
            _panStart = null;
            _panning = false;
            return dragged;
        }

        protected override void KeyBindDown(GUIBoundKeyEventArgs args)
        {
            if (args.Function != EngineKeyFunctions.UIClick)
                return;

            BeginPan(args.PointerLocation.Position / UIScale);
            args.Handle();
        }

        protected override void MouseMove(GUIMouseMoveEventArgs args) => MovePan(args.GlobalPosition);

        protected override void KeyBindUp(GUIBoundKeyEventArgs args)
        {
            if (args.Function == EngineKeyFunctions.UIClick)
                EndPan();
        }

        protected override void ControlFocusExited() => EndPan();

        protected override Vector2 ArrangeOverride(Vector2 finalSize)
        {
            var result = base.ArrangeOverride(finalSize);
            var scroll = _pendingScroll;
            _pendingScroll = null;
            if (_focusSelection)
            {
                _focusSelection = false;
                if (scroll == null && _graph?.FocusPosition is { } focus)
                    scroll = new Vector2(focus.X + TreeCardSize.X + 24 - finalSize.X, focus.Y - 6);
            }

            if (scroll is { } offset)
            {
                SetScrollValue(offset);
                return base.ArrangeOverride(finalSize);
            }

            return result;
        }
    }

    private sealed class GrimoireGraph(Color bright, Color dim, float zoom) : LayoutContainer
    {
        public Vector2? FocusPosition;
        public readonly List<(Vector2 Start, Vector2 End, bool Known)> Connections = [];

        protected override void Draw(DrawingHandleScreen handle)
        {
            base.Draw(handle);
            foreach (var (start, end, known) in Connections)
            {
                var colour = known ? bright : dim;
                var middle = (start.X + end.X) / 2;
                var bend = new Vector2(middle, start.Y);
                var turn = new Vector2(middle, end.Y);
                var shadow = Color.FromHex("#171418");
                var offset = new Vector2(0, 2);
                Line(start + offset, bend + offset, shadow);
                Line(bend + offset, turn + offset, shadow);
                Line(turn + offset, end + offset, shadow);
                Line(start, bend, colour);
                Line(bend, turn, colour);
                Line(turn, end, colour);
                var center = new Vector2((middle + end.X) / 2, end.Y);
                var left = center - new Vector2(4, 0);
                var top = center - new Vector2(0, 3);
                var right = center + new Vector2(4, 0);
                var bottom = center + new Vector2(0, 3);
                Line(left, top, colour);
                Line(top, right, colour);
                Line(right, bottom, colour);
                Line(bottom, left, colour);
            }

            void Line(Vector2 from, Vector2 to, Color color) => handle.DrawLine(from * (UIScale * zoom), to * (UIScale * zoom), color);
        }
    }

    private static RichTextLabel Paragraph(string text, Color? color = null, float zoom = 1)
    {
        var label = new RichTextLabel { HorizontalExpand = true, MouseFilter = MouseFilterMode.Ignore };
        var message = new FormattedMessage();
        message.PushColor(color ?? Paper);
        if (zoom != 1)
            message.PushTag(new MarkupNode("font", null, new Dictionary<string, MarkupParameter>
            {
                ["size"] = new(LongValue: (int) MathF.Round(FontTag.DefaultSize * zoom)),
            }));
        message.AddText(text);
        if (zoom != 1)
            message.Pop();
        message.Pop();
        label.SetMessage(message, tagsAllowed: [typeof(ColorTag), typeof(FontTag)]);
        return label;
    }

    private StyleBoxTexture Surface(string name, int inset)
    {
        var surface = new StyleBoxTexture
        {
            Texture = MenuTexture(name),
            Mode = StyleBoxTexture.StretchMode.Tile,
        };
        surface.SetPatchMargin(StyleBox.Margin.All, inset);
        surface.SetContentMarginOverride(StyleBox.Margin.All, 0);
        return surface;
    }

    private BookTheme CreateBookTheme(VampireClan clan)
    {
        var prefix = $"Pages/{clan.ToString().ToLowerInvariant()}_";
        var (title, edge, page) = clan switch
        {
            VampireClan.Nosferatu => ("#c2d0aa", "#778d70", "#87ab93bb"),
            VampireClan.Brujah => ("#efbb8c", "#ad7653", "#c9936dbb"),
            _ => ("#d9c8ed", "#9b82b7", "#aa91d7bb"),
        };
        return new BookTheme(clan, Color.FromHex(title), Color.FromHex(edge), Color.FromHex(page),
            MenuTexture(prefix + "book_backdrop"), Surface(prefix + "cover", 19), Surface(prefix + "stone_page", 11),
            Surface(prefix + "iron_card", 12), Surface(prefix + "blood_card", 12),
            Surface(prefix + "iron_tab", 7), Surface(prefix + "blood_tab", 7));
    }

    private sealed record BookTheme(VampireClan Clan, Color Title, Color Edge, Color PageTint, Texture Background,
        StyleBoxTexture Cover, StyleBoxTexture Page, StyleBoxTexture Card, StyleBoxTexture ChosenCard,
        StyleBoxTexture Tab, StyleBoxTexture ChosenTab);

    private static PanelContainer Panel(StyleBoxTexture surface) => new() { PanelOverride = surface };
}
