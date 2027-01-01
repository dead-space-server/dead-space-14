// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Client.UserInterface.Controls;
using Content.Shared.DeadSpace.Research;
using Content.Shared.DeadSpace.Research.Prototypes;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;

namespace Content.Client.DeadSpace.Research;

/// <summary>Таблица данных: из чего получается каждая область и для чего она нужна сама. Собирается из прототипов.</summary>
public sealed partial class ResearchFieldTableWindow : FancyWindow
{
    private const float NameWidth = 200f;
    private const float ComponentsWidth = 340f;

    private static readonly Color Accent = Color.FromHex("#c68cfa");
    private static readonly Color Background = Color.FromHex("#0d1420");
    private static readonly Color RowColor = Color.FromHex("#162131");
    private static readonly Color AltRowColor = Color.FromHex("#1b283a");
    private static readonly Color SwatchBorder = Color.FromHex("#9fb3c8");
    private static readonly Color MutedColor = Color.FromHex("#8595a8");

    private static readonly string[] Groups =
    [
        "research-mosaic-group-fundamental",
        "research-mosaic-group-compound",
        "research-mosaic-group-complex",
    ];

    [Dependency] private IEntityManager _ent = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    public ResearchFieldTableWindow()
    {
        IoCManager.InjectDependencies(this);
        Title = Loc.GetString("research-field-table-title");
        MinSize = new Vector2(800, 360);
        SetSize = new Vector2(960, 720);

        var mosaic = _ent.System<SharedResearchMosaicSystem>();
        var fields = _proto.EnumeratePrototypes<ResearchFieldPrototype>()
            .OrderBy(field => Loc.GetString(field.Name))
            .ToList();

        var rows = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 2,
            HorizontalExpand = true,
        };
        foreach (var group in fields.GroupBy(mosaic.GetComplexity).OrderBy(group => group.Key))
        {
            rows.AddChild(new Label
            {
                Text = Loc.GetString(Groups[group.Key]),
                StyleClasses = { "LabelHeading" },
                FontColorOverride = Accent,
                Margin = new Thickness(4, 10, 0, 4),
            });

            var alternate = false;
            foreach (var field in group)
            {
                var used = fields.Where(other => other.Components.Contains(field.ID)).ToList();
                var row = MakeRow(MakeField(field), MakeComponents(field), MakeUsed(used));
                row.Margin = new Thickness(8, 6);
                var panel = new PanelContainer
                {
                    PanelOverride = new StyleBoxFlat { BackgroundColor = alternate ? AltRowColor : RowColor },
                    HorizontalExpand = true,
                };
                panel.AddChild(row);
                rows.AddChild(panel);
                alternate = !alternate;
            }
        }

        var scroll = new ScrollContainer { HScrollEnabled = false, HorizontalExpand = true, VerticalExpand = true };
        scroll.AddChild(rows);

        // Заголовки стоят над прокруткой и остаются на виду.
        var header = MakeRow(MakeHeader("field"), MakeHeader("components"), MakeHeader("used"));
        header.Margin = new Thickness(8, 0);
        var content = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 4,
            Margin = new Thickness(8),
        };
        content.AddChild(header);
        content.AddChild(new PanelContainer { StyleClasses = { "LowDivider" } });
        content.AddChild(scroll);

        // Своя непрозрачная подложка: сквозь окно интерфейса просвечивает чат.
        var background = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat { BackgroundColor = Background },
            HorizontalExpand = true,
            VerticalExpand = true,
        };
        background.AddChild(content);
        ContentsContainer.AddChild(background);
    }

    private static BoxContainer MakeRow(Control name, Control components, Control used)
    {
        name.SetWidth = NameWidth;
        components.SetWidth = ComponentsWidth;
        used.HorizontalExpand = true;
        var row = new BoxContainer { SeparationOverride = 12, HorizontalExpand = true };
        row.AddChild(name);
        row.AddChild(components);
        row.AddChild(used);
        return row;
    }

    private static Label MakeHeader(string key)
    {
        return new Label { Text = Loc.GetString($"research-field-table-{key}"), FontColorOverride = MutedColor };
    }

    private Control MakeComponents(ResearchFieldPrototype field)
    {
        if (field.IsBase)
            return MakeMuted("research-field-table-base");

        var box = new BoxContainer { SeparationOverride = 6, VerticalAlignment = VAlignment.Center };
        for (var i = 0; i < field.Components.Count; i++)
        {
            if (i > 0)
                box.AddChild(new Label { Text = "+", FontColorOverride = MutedColor });
            box.AddChild(MakeField(_proto.Index(field.Components[i])));
        }

        return box;
    }

    private static Control MakeUsed(List<ResearchFieldPrototype> used)
    {
        if (used.Count == 0)
            return MakeMuted("research-field-table-unused");

        var box = new WrapContainer { SeparationOverride = 14, CrossSeparationOverride = 4 };
        foreach (var field in used)
        {
            box.AddChild(MakeField(field));
        }

        return box;
    }

    private static Label MakeMuted(string key)
    {
        return new Label { Text = Loc.GetString(key), FontColorOverride = MutedColor, VerticalAlignment = VAlignment.Center };
    }

    /// <summary>Цвет области показывает только квадрат: тёмные цвета в тексте не читаются.</summary>
    private static BoxContainer MakeField(ResearchFieldPrototype field)
    {
        var box = new BoxContainer { SeparationOverride = 6, VerticalAlignment = VAlignment.Center };
        box.AddChild(new PanelContainer
        {
            PanelOverride = new StyleBoxFlat
            {
                BackgroundColor = field.Color,
                BorderColor = SwatchBorder,
                BorderThickness = new Thickness(1),
            },
            MinSize = new Vector2(14, 14),
            VerticalAlignment = VAlignment.Center,
        });
        box.AddChild(new Label { Text = Loc.GetString(field.Name) });
        return box;
    }
}
