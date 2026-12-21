// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Actions.Components;
using Content.Client.DeadSpace.Changeling;
using Content.Shared.DeadSpace.Venus;
using Content.Shared.Nutrition.Components;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client.DeadSpace.AbilityPreview;

internal static class AbilityReadout
{
    public static bool IsSkill(string? id) => ChangelingReadout.IsSkill(id) || PlantSkill(id, out _);

    public static bool PlantSkill(string? id, out VenusSkill skill)
    {
        const string prefix = "ActionVenus";
        skill = default;
        return id != null && id.StartsWith(prefix, StringComparison.Ordinal) &&
            Enum.TryParse(id.AsSpan(prefix.Length), out skill);
    }

    internal static bool OnCooldown(ActionComponent action)
        => action.Cooldown?.End > IoCManager.Resolve<IGameTiming>().CurTime;

    internal static string Hint(IEntityManager entities, EntityUid uid)
    {
        var meta = entities.GetComponent<MetaDataComponent>(uid);
        if (meta.EntityPrototype == null)
            return string.Empty;
        var hint = Hint(meta.EntityPrototype, IoCManager.Resolve<IComponentFactory>());
        var action = entities.GetComponent<ActionComponent>(uid);
        if (PlantSkill(meta.EntityPrototype.ID, out var skill) && action.AttachedEntity is { } owner &&
            entities.TryGetComponent<VenusMotherComponent>(owner, out var plant))
        {
            hint += "\n" + plant.Status();
            var choice = skill switch
            {
                VenusSkill.Season or VenusSkill.Bloom => $"venus-season-{plant.Season}",
                VenusSkill.Offer or VenusSkill.Gift => $"venus-gift-{plant.Gift}",
                VenusSkill.Fruit or VenusSkill.Flavour => $"venus-taste-{plant.Taste}",
                _ => null,
            };
            if (choice != null)
                hint += "\n" + Loc.GetString(choice);
            var index = skill switch
            {
                VenusSkill.Root => plant.Root,
                VenusSkill.Maw => plant.Maw,
                VenusSkill.Vine => plant.Vine,
                VenusSkill.Crown => plant.Crown,
                _ => -1,
            };
            if (index >= 0)
                hint += "\n" + Loc.GetString($"venus-{skill.ToString().ToLowerInvariant()}-{index}");
        }
        if (action.AttachedEntity is { } body && entities.TryGetComponent<VenusCaptiveComponent>(body, out var captive))
        {
            var left = (int) Math.Ceiling((captive.Deadline - IoCManager.Resolve<IGameTiming>().CurTime).TotalSeconds);
            hint += "\n" + Loc.GetString("venus-deadline", ("seconds", Math.Max(0, left)));
        }
        if (action.Cooldown is { } timer)
        {
            var seconds = (int) Math.Ceiling((timer.End - IoCManager.Resolve<IGameTiming>().CurTime).TotalSeconds);
            if (seconds > 0)
                hint += "\n" + Loc.GetString("changeling-recharging", ("seconds", seconds));
        }
        return hint;
    }

    internal static string Tooltip(EntityPrototype prototype, IComponentFactory factory)
    {
        var hint = Hint(prototype, factory);
        var name = FormattedMessage.RemoveMarkupPermissive(prototype.Name);
        var description = FormattedMessage.RemoveMarkupPermissive(prototype.Description);
        return (hint.Length > 0 ? $"{name}\n{hint}\n{description}" : $"{name}\n{description}").TrimEnd();
    }

    internal static Control Card(string text)
    {
        var lines = text.Split('\n', 2);
        return Card(FormattedMessage.FromUnformatted(lines[0]),
            FormattedMessage.FromUnformatted(lines.Length == 2 ? lines[1] : string.Empty));
    }

    internal static Control Card(FormattedMessage title, FormattedMessage content)
    {
        var pane = new PanelContainer
        {
            MouseFilter = Control.MouseFilterMode.Ignore,
            MinWidth = 340,
            MaxWidth = 340,
            PanelOverride = new StyleBoxFlat(Color.FromHex("#171d26fb"))
            {
                BorderColor = Color.FromHex("#905462"),
                BorderThickness = new Thickness(2, 0, 0, 0),
            },
        };
        var body = new BoxContainer
        {
            MouseFilter = Control.MouseFilterMode.Ignore,
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Margin = new Thickness(11, 8),
            SeparationOverride = 5,
        };
        pane.AddChild(body);
        var name = new RichTextLabel { MaxWidth = 314, MouseFilter = Control.MouseFilterMode.Ignore };
        var details = new RichTextLabel { MaxWidth = 314, MouseFilter = Control.MouseFilterMode.Ignore };
        name.SetMessage(title, Color.FromHex("#ffcc9b"));
        details.SetMessage(content, Color.FromHex("#dce3ed"));
        body.AddChild(name);
        body.AddChild(details);
        return pane;
    }

    private static string Hint(EntityPrototype prototype, IComponentFactory factory)
    {
        var parts = new List<string>();
        var id = prototype.ID;
        if (id != "ActionChangelingLendFace" && prototype.TryComp<TargetActionComponent>(out var target, factory) && target.Range > 0)
            parts.Add(Loc.GetString("changeling-reach", ("tiles", Math.Round(target.Range, 2))));
        if (Radius(id) > 0)
            parts.Add(Loc.GetString("changeling-radius", ("tiles", Math.Round(Radius(id), 2))));
        if (PlantSkill(id, out var skill) && VenusMotherComponent.Cost(skill) is var cost && cost > 0)
            parts.Add(Loc.GetString("venus-water", ("amount", cost)));
        if ((!ChangelingReadout.IsSkill(id) || !ChangelingReadout.AppendCost(prototype, factory, parts)) &&
            prototype.TryComp<ActionComponent>(out var action, factory) && action.UseDelay is { } delay)
            parts.Add(Loc.GetString("changeling-delay", ("seconds", delay.TotalSeconds)));
        return string.Join("  ·  ", parts);
    }

    public static float Radius(string id) => PlantSkill(id, out var skill)
        ? VenusMotherComponent.Radius(skill)
        : ChangelingReadout.Radius(id);
}
