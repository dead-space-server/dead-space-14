// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.Actions.Components;
using Content.Shared.DeadSpace.Changeling;
using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using Robust.Shared.Timing;

using Content.Client.DeadSpace.AbilityPreview;

namespace Content.Client.DeadSpace.Changeling;

[UsedImplicitly]
public sealed partial class ChangelingGenomeBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private const string GenomeArt = "/Textures/_DeadSpace/Changeling/genome.rsi";
    private const string ActionArt = "/Textures/_DeadSpace/Changeling/actions.rsi";
    private static readonly Color Canvas = Color.FromHex("#181e26");
    private static readonly Color ReadingInk = Color.FromHex("#e1e6e9");
    private static readonly Color MutedInk = Color.FromHex("#b9c3ca");

    private ChangelingGenomeWindow? _window;
    private BoxContainer? _body;
    private ChangelingGenomeState? _displayed;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<ChangelingGenomeWindow>();
        _displayed = null;
        _body = FillWindow(_window);
        if (State is ChangelingGenomeState state)
            UpdateState(state);
        _window.OpenCentered();
    }

    internal static BoxContainer FillWindow(ChangelingGenomeWindow window)
    {
        var body = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            Margin = new Thickness(5, 4),
            SeparationOverride = 6,
        };
        window.Body.AddChild(new ScrollContainer
        {
            HorizontalExpand = true,
            VerticalExpand = true,
            HScrollEnabled = false,
            Children = { body },
        });
        return body;
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        if (_window == null || _body == null || state is not ChangelingGenomeState genome)
            return;
        if (_displayed is { } prev && prev.Primary == genome.Primary &&
            prev.Progress == genome.Progress && prev.RegrowCost == genome.RegrowCost &&
            prev.CanRevert == genome.CanRevert && prev.MonsterDrain == genome.MonsterDrain &&
            prev.UltimateReady == genome.UltimateReady && prev.Genes.SequenceEqual(genome.Genes) &&
            prev.Morphs.SequenceEqual(genome.Morphs) && prev.Pair == genome.Pair &&
            prev.JobIcon == genome.JobIcon && prev.Face == genome.Face && prev.Faces.SequenceEqual(genome.Faces))
            return;
        _displayed = genome;
        _window.SetForm(SkinKey(genome));
        DrawGenome(_body, genome, SendMessage, Owner);
    }

    private static void DrawPair(BoxContainer panel, ChangelingGenomeState state, Action<ChangelingGenomeMessage> send)
    {
        var genes = state.Genes.Where(g => g.Open).Select(g => g.Form).ToHashSet();
        var pairs = Enum.GetValues<ChangelingPair>().Where(p => ChangelingPairs.Available(p, genes)).ToArray();
        if (pairs.Length < 2)
            return;
        var choices = new OptionButton { HorizontalExpand = true };
        foreach (var pair in pairs)
            choices.AddItem(Loc.GetString($"ling-pair-{pair.ToString().ToLowerInvariant()}"), (int) pair);
        choices.SelectId((int) state.Pair);
        choices.OnItemSelected += e => send(new ChangelingGenomeMessage(ChangelingGenomeCommand.Pair,
            morph: ((ChangelingPair) e.Id).ToString()));
        panel.AddChild(choices);
        if (state.Pair != ChangelingPair.None)
            panel.AddChild(new RichTextLabel
            {
                Text = Loc.GetString($"ling-pair-{state.Pair.ToString().ToLowerInvariant()}-hint"),
                HorizontalExpand = true,
            });
        if (state.Pair != ChangelingPair.Masquerade)
            return;
        var faces = new OptionButton { HorizontalExpand = true };
        faces.AddItem(Loc.GetString("ling-pair-current"), 0);
        for (var i = 0; i < state.Faces.Length; i++)
            faces.AddItem(state.Faces[i].Name, i + 1);
        faces.SelectId(Array.FindIndex(state.Faces, f => f.Key == state.Face) + 1);
        faces.OnItemSelected += e => send(new ChangelingGenomeMessage(ChangelingGenomeCommand.Face,
            morph: e.Id == 0 ? null : state.Faces[e.Id - 1].Key));
        panel.AddChild(faces);
    }

    private static string SkinKey(ChangelingGenomeState genome) => genome.RegrowCost > 0 ? "worm" :
        genome.MonsterDrain >= 0 ? "monster" : FormKey(genome.Primary);

    private sealed class ReserveLabel : Label
    {
        private readonly EntityUid? _owner;
        private readonly int _progress;
        private readonly List<(Button Button, int Price, TimeSpan ReadyAt)> _costs = [];
        private readonly Robust.Shared.Timing.IGameTiming _timing = IoCManager.Resolve<Robust.Shared.Timing.IGameTiming>();
        private int _amount;
        private float _wait;

        public ReserveLabel(ChangelingGenomeState genome, EntityUid? owner)
        {
            _owner = owner;
            _progress = genome.Progress;
            FontColorOverride = ReadingInk;
            SetAmount(genome.Biomass);
        }

        public void Track(Button button, int price, TimeSpan readyAt = default)
        {
            _costs.Add((button, price, readyAt));
            button.Disabled = _amount < price || _timing.CurTime < readyAt;
        }

        protected override void FrameUpdate(FrameEventArgs args)
        {
            base.FrameUpdate(args);
            if (_owner is not { } body || (_wait -= args.DeltaSeconds) > 0)
                return;
            _wait = 0.2f;
            var value = (int) ChangelingSkills.Reserve(IoCManager.Resolve<IEntityManager>(), body);
            if (value != _amount)
                SetAmount(value);
            foreach (var (button, price, readyAt) in _costs)
                button.Disabled = value < price || _timing.CurTime < readyAt;
        }

        private void SetAmount(int value)
        {
            _amount = value;
            Text = Loc.GetString("changeling-genome-status", ("progress", _progress), ("biomass", value));
        }
    }

    internal static void DrawGenome(BoxContainer body, ChangelingGenomeState genome, Action<ChangelingGenomeMessage> send,
        EntityUid? owner = null)
    {
        body.RemoveAllChildren();
        var skin = GetSkin(SkinKey(genome));
        var reserve = new ReserveLabel(genome, owner);
        if (genome.Primary == null && genome.RegrowCost == 0)
        {
            DrawPrimaryForms(body, genome, send, reserve);
            return;
        }

        var split = new BoxContainer { SeparationOverride = 11 };
        body.AddChild(split);
        split.AddChild(CreateBanner(genome, skin, reserve));
        var controls = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = 6,
        };
        split.AddChild(controls);
        if (genome.RegrowCost == 0 && !genome.CanRevert && genome.MonsterDrain < 0)
            DrawPair(controls, genome, send);
        if (genome.MonsterDrain >= 0)
        {
            var status = genome.MonsterDrain == 0
                ? Loc.GetString("changeling-monster-grace")
                : Loc.GetString("changeling-monster-drain", ("amount", genome.MonsterDrain));
            controls.AddChild(Notice(status, skin));
        }
        if (genome.CanRevert)
        {
            AddButton(send, controls, Loc.GetString("changeling-genome-revert"), true,
                new ChangelingGenomeMessage(ChangelingGenomeCommand.Revert));
            return;
        }

        if (genome.RegrowCost > 0)
        {
            controls.AddChild(Notice(Loc.GetString("changeling-genome-regrowth", ("cost", genome.RegrowCost)), skin));
            var grow = AddButton(send, controls, Loc.GetString("changeling-genome-grow"), genome.Biomass >= genome.RegrowCost,
                new ChangelingGenomeMessage(ChangelingGenomeCommand.Select, genome.Primary.GetValueOrDefault()));
            reserve.Track(grow, genome.RegrowCost);
            return;
        }

        if (genome.Genes.Any(gene => gene.Open && gene.Form == ChangelingForm.Envy))
        {
            var icons = IoCManager.Resolve<IPrototypeManager>().EnumeratePrototypes<Content.Shared.Roles.JobPrototype>()
                .Where(job => !string.IsNullOrEmpty(job.Name))
                .OrderBy(job => job.LocalizedName).DistinctBy(job => job.Icon.Id).ToArray();
            var choose = new OptionButton { HorizontalExpand = true };
            choose.AddItem(Loc.GetString("changeling-icon-default"), 0);
            var selected = 0;
            for (var i = 0; i < icons.Length; i++)
            {
                choose.AddItem(icons[i].LocalizedName, i + 1);
                if (icons[i].Icon.Id == genome.JobIcon)
                    selected = i + 1;
            }
            choose.SelectId(selected);
            choose.OnItemSelected += args =>
            {
                choose.SelectId(args.Id);
                send(new ChangelingGenomeMessage(ChangelingGenomeCommand.JobIcon,
                    morph: args.Id == 0 ? null : icons[args.Id - 1].Icon.Id));
            };
            controls.AddChild(new Label { Text = Loc.GetString("changeling-icon-label") });
            controls.AddChild(choose);
        }

        controls.AddChild(Notice(Loc.GetString("changeling-wheel-help"), skin));
        var genes = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 3 };
        controls.AddChild(genes);
        foreach (var gene in genome.Genes)
        {
            var active = gene.Open;
            var row = new BoxContainer { HorizontalExpand = true, SeparationOverride = 8, Margin = new Thickness(7, 1) };
            var form = FormKey(gene.Form);
            var name = $"changeling-form-{form}";
            row.AddChild(Glyph($"form_{form}"));
            row.AddChild(new Label
            {
                Text = Loc.GetString(name),
                FontColorOverride = active ? GetSkin(form).Ink : ReadingInk,
                HorizontalExpand = true,
                ToolTip = Loc.GetString($"{name}-desc"),
            });
            if (gene.Open)
                row.AddChild(new Label { Text = Loc.GetString("changeling-genome-active"), FontColorOverride = GetSkin(form).Ink });
            else if (gene.Sample)
                AddButton(send, row, Loc.GetString("changeling-genome-implant"), true,
                    new ChangelingGenomeMessage(ChangelingGenomeCommand.Implant, gene.Form));
            else
                row.AddChild(new Label
                {
                    Text = gene.Donor ?? Loc.GetString("changeling-genome-unknown"),
                    FontColorOverride = MutedInk,
                });

            var group = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 2 };
            group.AddChild(row);
            if (gene.Open)
                group.AddChild(FormAbilities(gene.Form));
            genes.AddChild(Plate(group, active ? GetSkin(form).Surface : Canvas, GetSkin(form).Edge,
                new Thickness(active ? 3 : 1, 0, 0, 1)));
        }

        foreach (var morph in genome.Morphs)
        {
            var dragon = morph.Id == "MobDragon";
            var row = new BoxContainer { SeparationOverride = 8, Margin = new Thickness(7, 1) };
            row.AddChild(Glyph(dragon ? "dragon" : "record_fauna"));
            var button = AddButton(send, row, Loc.GetString("changeling-genome-morph", ("form", morph.Name), ("cost", morph.Cost)),
                genome.Biomass >= morph.Cost,
                new ChangelingGenomeMessage(ChangelingGenomeCommand.Morph, morph: morph.Id));
            reserve.Track(button, morph.Cost, morph.ReadyAt);
            if (morph.ReadyAt != TimeSpan.Zero)
                row.AddChild(new ChangelingClock(morph.ReadyAt, true));
            button.HorizontalExpand = true;
            controls.AddChild(Plate(row, skin.Surface, skin.Edge, new Thickness(1)));
            if (dragon)
            {
                var warning = Loc.GetString("changeling-genome-dragon-warning");
                button.ToolTip = warning;
                controls.AddChild(Notice(warning, skin));
            }
        }
    }

    private static void DrawPrimaryForms(BoxContainer body, ChangelingGenomeState genome, Action<ChangelingGenomeMessage> send, ReserveLabel reserve)
    {
        var title = new Label
        {
            Text = Loc.GetString("changeling-genome-primary"),
            Align = Label.AlignMode.Center,
            StyleClasses = { "LabelHeading" },
            FontColorOverride = GetSkin("dormant").Ink,
        };
        var focus = new Label
        {
            Text = Loc.GetString("changeling-genome-focus-dormant"),
            Align = Label.AlignMode.Center,
            FontColorOverride = MutedInk,
        };
        body.AddChild(title);
        body.AddChild(focus);
        reserve.Align = Label.AlignMode.Center;
        body.AddChild(reserve);

        var cards = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical, SeparationOverride = 8 };
        body.AddChild(cards);
        var row = new BoxContainer { HorizontalAlignment = Control.HAlignment.Center, SeparationOverride = 8 };
        cards.AddChild(row);
        var selection = new List<ContainerButton>();
        var caption = new Label
        {
            Align = Label.AlignMode.Center,
            Margin = new Thickness(14, 4),
            MouseFilter = Control.MouseFilterMode.Ignore,
        };
        var confirm = new ContainerButton
        {
            Visible = false,
            HorizontalAlignment = Control.HAlignment.Center,
            MinSize = new Vector2(186, 36),
            Margin = new Thickness(0, 6, 0, 0),
            Children = { caption },
        };
        ChangelingGenomeWindow.StyleInteraction(confirm);
        ChangelingForm? selected = null;
        confirm.OnPressed += _ =>
        {
            if (selected is { } form)
                send(new ChangelingGenomeMessage(ChangelingGenomeCommand.Select, form));
        };

        foreach (var gene in genome.Genes)
        {
            if (row.ChildCount == 4)
            {
                row = new BoxContainer { HorizontalAlignment = Control.HAlignment.Center, SeparationOverride = 8 };
                cards.AddChild(row);
            }
            var form = FormKey(gene.Form);
            var material = GetSkin(form);
            var name = $"changeling-form-{form}";
            var copy = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Vertical,
                MouseFilter = Control.MouseFilterMode.Ignore,
                Margin = new Thickness(5, 6),
                Align = BoxContainer.AlignMode.Center,
                SeparationOverride = 5,
                Children =
                {
                    Glyph(form, GenomeArt),
                    new Label { Text = Loc.GetString(name), Align = Label.AlignMode.Center, FontColorOverride = material.Ink,
                        MouseFilter = Control.MouseFilterMode.Ignore },
                },
            };
            var card = new ContainerButton
            {
                MinSize = new Vector2(138, 106),
                StyleBoxOverride = ChangelingGenomeWindow.Shell(form, 8),
                ToolTip = Loc.GetString($"{name}-desc"),
                Children = { copy },
            };
            selection.Add(card);
            card.OnPressed += _ =>
            {
                selected = gene.Form;
                title.FontColorOverride = material.Ink;
                focus.Text = Loc.GetString($"changeling-genome-focus-{form}");
                caption.Text = Loc.GetString("changeling-genome-select-primary", ("form", Loc.GetString(name)));
                caption.FontColorOverride = material.Ink;
                confirm.StyleBoxOverride = card.StyleBoxOverride;
                confirm.ToolTip = card.ToolTip;
                confirm.Visible = true;
                foreach (var option in selection)
                    option.Modulate = option == card ? Color.White : Color.FromHex("#cccccc");
            };
            row.AddChild(card);
        }

        body.AddChild(confirm);
    }

    private static PanelContainer CreateBanner(ChangelingGenomeState genome, GenomeSkin skin, ReserveLabel reserve)
    {
        var title = skin.Key switch
        {
            "dormant" => Loc.GetString("changeling-genome-primary"),
            "worm" => Loc.GetString("changeling-genome-title-worm"),
            "monster" => Loc.GetString("changeling-genome-title-monster"),
            _ => Loc.GetString("changeling-core-title"),
        };
        reserve.Margin = new Thickness(7, 3);
        var summary = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            MinWidth = 220,
            MaxWidth = 220,
            VerticalAlignment = Control.VAlignment.Top,
            SeparationOverride = 5,
            Children =
            {
                Glyph(skin.Key, GenomeArt),
                new Label
                {
                    Text = title,
                    FontColorOverride = skin.Ink,
                    ClipText = true,
                    StyleClasses =
                    {
                        skin.Key is "monster" or "worm" or "dormant"
                            ? "LabelHeading"
                            : "LabelHeadingBigger",
                    },
                },
                WrappedText(Loc.GetString(genome.RegrowCost > 0 || genome.MonsterDrain >= 0
                    ? $"changeling-genome-focus-{skin.Key}" : "changeling-genome-combine"), MutedInk),
                Plate(reserve, Canvas, skin.Edge, new Thickness(0, 0, 0, 1)),
            },
        };
        summary.AddChild(new ChangelingClock(genome.UltimateReady));
        if (!genome.CanRevert && genome.RegrowCost == 0)
            summary.AddChild(WrappedText(Loc.GetString("changeling-implant-help"), MutedInk));
        return new PanelContainer
        {
            PanelOverride = ChangelingGenomeWindow.Shell(skin.Key, 8),
            VerticalAlignment = Control.VAlignment.Top,
            Children = { new BoxContainer { Margin = new Thickness(11), Children = { summary } } },
        };
    }

    private static GridContainer FormAbilities(ChangelingForm form)
    {
        var grid = new GridContainer { Columns = 7, HSeparationOverride = 4, VSeparationOverride = 3,
            Margin = new Thickness(46, 0, 2, 6), HorizontalAlignment = Control.HAlignment.Left };
        var prototypes = IoCManager.Resolve<IPrototypeManager>();
        var components = IoCManager.Resolve<IComponentFactory>();
        var resources = IoCManager.Resolve<IResourceCache>();
        var textures = new ResPath("/Textures");
        var gene = prototypes.EnumeratePrototypes<ChangelingFormPrototype>().Single(prototype => prototype.Form == form);
        foreach (var id in ChangelingSkills.Abilities(gene))
        {
            if (!prototypes.TryIndex(id, out var prototype) ||
                !prototype.TryComp<ActionComponent>(out var action, components) || action.Icon == null)
                continue;

            var icon = action.Icon switch
            {
                SpriteSpecifier.Rsi rsi => resources.GetResource<RSIResource>(textures / rsi.RsiPath).RSI[rsi.RsiState].Frame0,
                SpriteSpecifier.Texture texture => resources.GetResource<TextureResource>(textures / texture.TexturePath).Texture,
                _ => null,
            };
            if (icon == null)
                continue;

            grid.AddChild(Plate(new TextureRect
            {
                Texture = icon,
                SetSize = new Vector2(32),
                Stretch = TextureRect.StretchMode.KeepAspectCentered,
                TooltipSupplier = _ => AbilityReadout.Card(AbilityReadout.Tooltip(prototype, components)),
            }, Canvas, Color.FromHex("#514953"), new Thickness(1)));
        }
        return grid;
    }

    internal readonly record struct GenomeSkin(string Key, Color Surface, Color Edge, Color Ink);

    private static string FormKey(ChangelingForm? form) => form?.ToString().ToLowerInvariant() ?? "dormant";

    internal static GenomeSkin GetSkin(string key)
    {
        var (surface, edge, ink) = key switch
        {
            "worm" => ("#301e26", "#754650", "#edacaf"),
            "monster" => ("#212d28", "#60765d", "#d0dcaa"),
            "envy" => ("#202e29", "#637f64", "#c7dab1"),
            "greed" => ("#202d39", "#5c7993", "#c5ddeb"),
            "wrath" => ("#362426", "#a35750", "#f2b4a1"),
            "lust" => ("#322532", "#987484", "#ead0bd"),
            "sloth" => ("#352b22", "#9b744c", "#efd29d"),
            "hunger" => ("#362229", "#95555c", "#f2bcaf"),
            "pride" => ("#29263c", "#786699", "#dbccf0"),
            "honk" => ("#342636", "#a57276", "#f5d992"),
            _ => ("#252b37", "#62748b", "#d2dfea"),
        };
        return new GenomeSkin(key, Color.FromHex(surface), Color.FromHex(edge), Color.FromHex(ink));
    }

    private static PanelContainer Notice(string text, GenomeSkin skin) => Plate(new BoxContainer
    {
        Margin = new Thickness(8, 5),
        Children = { WrappedText(text, ReadingInk) },
    }, skin.Surface, skin.Edge, new Thickness(2, 0, 0, 1));

    private static RichTextLabel WrappedText(string text, Color color)
    {
        var label = new RichTextLabel { HorizontalExpand = true };
        label.SetMessage(FormattedMessage.FromUnformatted(text), color);
        return label;
    }

    private static PanelContainer Plate(Control child, Color fill, Color edge, Thickness border) => new()
    {
        PanelOverride = new StyleBoxFlat(fill) { BorderColor = edge, BorderThickness = border },
        Children = { child },
    };

    private static TextureRect Glyph(string state, string path = ActionArt)
    {
        var cache = IoCManager.Resolve<IResourceCache>();
        var icons = cache.GetResource<RSIResource>(path).RSI;
        return new TextureRect
        {
            Texture = icons[state].Frame0,
            Stretch = TextureRect.StretchMode.KeepCentered,
            MouseFilter = Control.MouseFilterMode.Ignore,
        };
    }

    private static Button AddButton(Action<ChangelingGenomeMessage> send, Control parent, string text, bool usable,
        ChangelingGenomeMessage message)
    {
        var button = new Button { Text = text, Disabled = !usable };
        button.OnPressed += _ => send(message);
        parent.AddChild(button);
        return button;
    }
}
