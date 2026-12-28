// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Client.Guidebook.Richtext;
using Content.Shared.DeadSpace.Research;
using Content.Shared.DeadSpace.Research.Prototypes;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.Research;

/// <summary>Справочник всех областей данных. Собирается из прототипов, поэтому не устаревает.</summary>
[UsedImplicitly]
public sealed partial class GuideResearchFieldsEmbed : BoxContainer, IDocumentTag
{
    [Dependency] private IEntityManager _ent = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    public GuideResearchFieldsEmbed()
    {
        IoCManager.InjectDependencies(this);
        Orientation = LayoutOrientation.Vertical;
        HorizontalExpand = true;
        SeparationOverride = 10;
    }

    public bool TryParseTag(Dictionary<string, string> args, [NotNullWhen(true)] out Control? control)
    {
        var mosaic = _ent.System<SharedResearchMosaicSystem>();
        var fields = _proto.EnumeratePrototypes<ResearchFieldPrototype>()
            .OrderBy(mosaic.GetComplexity)
            .ThenBy(field => Loc.GetString(field.Name))
            .ToList();
        var experiments = _proto.EnumeratePrototypes<ResearchExperimentPrototype>().ToList();

        foreach (var field in fields)
        {
            var msg = new FormattedMessage();
            msg.AddMarkupOrThrow($"[bold]{GetName(field)}[/bold]");
            msg.PushNewline();
            msg.AddMarkupOrThrow(Loc.GetString(field.Description));
            msg.PushNewline();
            msg.AddMarkupOrThrow(Loc.GetString("research-field-guide-related",
                ("fields", string.Join(", ", fields.Where(other => mosaic.AreFieldsRelated(field.ID, other.ID)).Select(GetName)))));

            var sources = experiments
                .Where(experiment => experiment.Reward.ContainsKey(field.ID))
                .Select(experiment => Loc.GetString(experiment.Name))
                .Order()
                .ToList();
            if (sources.Count > 0)
            {
                msg.PushNewline();
                msg.AddMarkupOrThrow(Loc.GetString("research-field-guide-experiments", ("experiments", string.Join(", ", sources))));
            }

            var label = new RichTextLabel { HorizontalExpand = true };
            label.SetMessage(msg);
            AddChild(label);
        }

        control = this;
        return true;
    }

    private static string GetName(ResearchFieldPrototype field)
    {
        return $"[color={field.Color.ToHex()}]{Loc.GetString(field.Name)}[/color]";
    }
}
