// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Client.Message;
using Content.Client.UserInterface.Controls;
using Content.Shared.DeadSpace.Research;
using Content.Shared.DeadSpace.Research.Prototypes;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;

namespace Content.Client.DeadSpace.Research;

/// <summary>Таблица данных: из чего получается каждая область и для чего она нужна сама. Собирается из прототипов.</summary>
public sealed partial class ResearchFieldTableWindow : FancyWindow
{
    [Dependency] private IEntityManager _ent = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    public ResearchFieldTableWindow()
    {
        IoCManager.InjectDependencies(this);
        Title = Loc.GetString("research-field-table-title");
        MinSize = new Vector2(560, 360);
        SetSize = new Vector2(760, 620);

        var grid = new GridContainer { Columns = 3, HSeparationOverride = 16, VSeparationOverride = 8, Margin = new Thickness(8) };
        foreach (var header in new[] { "field", "components", "used" })
        {
            grid.AddChild(new Label { Text = Loc.GetString($"research-field-table-{header}"), StyleClasses = { "LabelHeading" } });
        }

        var mosaic = _ent.System<SharedResearchMosaicSystem>();
        var fields = _proto.EnumeratePrototypes<ResearchFieldPrototype>()
            .OrderBy(mosaic.GetComplexity)
            .ThenBy(field => Loc.GetString(field.Name))
            .ToList();
        foreach (var field in fields)
        {
            var name = new BoxContainer { SeparationOverride = 6, VerticalAlignment = VAlignment.Top };
            name.AddChild(new PanelContainer
            {
                PanelOverride = new StyleBoxFlat { BackgroundColor = field.Color },
                MinSize = new Vector2(14, 14),
                VerticalAlignment = VAlignment.Center,
            });
            name.AddChild(new Label { Text = Loc.GetString(field.Name) });
            grid.AddChild(name);

            grid.AddChild(MakeCell(field.IsBase
                ? Loc.GetString("research-field-table-base")
                : string.Join(" + ", field.Components.Select(id => GetName(_proto.Index(id)))), 230));
            grid.AddChild(MakeCell(string.Join(", ", fields.Where(other => other.Components.Contains(field.ID)).Select(GetName)), 260));
        }

        var scroll = new ScrollContainer { HorizontalExpand = true, VerticalExpand = true };
        scroll.AddChild(grid);
        ContentsContainer.AddChild(scroll);
    }

    private static RichTextLabel MakeCell(string markup, float width)
    {
        var label = new RichTextLabel { MaxWidth = width, VerticalAlignment = VAlignment.Top };
        label.SetMarkup(markup);
        return label;
    }

    private static string GetName(ResearchFieldPrototype field)
    {
        return $"[color={field.Color.ToHex()}]{Loc.GetString(field.Name)}[/color]";
    }
}
