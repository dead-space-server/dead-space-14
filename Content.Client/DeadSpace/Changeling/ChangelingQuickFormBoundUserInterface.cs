// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Client.Actions;
using Content.Client.UserInterface.Controls;
using Content.Client.UserInterface.Systems.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.DeadSpace.Changeling;
using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

using Content.Client.DeadSpace.AbilityPreview;

namespace Content.Client.DeadSpace.Changeling;

[UsedImplicitly]
public sealed partial class ChangelingQuickFormBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private SimpleRadialMenu? _menu;
    private bool _shown;
    private ChangelingForm[] _displayed = [];

    protected override void Open()
    {
        base.Open();
        _shown = false;
        _menu = this.CreateWindow<SimpleRadialMenu>();
        if (State is ChangelingGenomeState state)
            UpdateState(state);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        if (_menu == null || state is not ChangelingGenomeState genome)
            return;

        var unlocked = genome.Genes.Where(g => g.Open).Select(g => g.Form).ToArray();
        if (_shown && unlocked.SequenceEqual(_displayed))
            return;
        _displayed = unlocked;
        var entities = IoCManager.Resolve<IEntityManager>();
        var controller = IoCManager.Resolve<IUserInterfaceManager>().GetUIController<ActionUIController>();
        var actions = entities.System<ActionsSystem>().GetClientActions()
            .Where(a => a.Comp.AttachedEntity == Owner && entities.GetComponent<MetaDataComponent>(a).EntityPrototype != null)
            .GroupBy(a => entities.GetComponent<MetaDataComponent>(a).EntityPrototype!.ID)
            .ToDictionary(g => g.Key, g => g.First());
        if (!Populate(_menu, unlocked, actions, controller.TriggerOwnedAction, genome.UltimateReady))
        {
            Close();
            return;
        }
        if (_shown)
            return;
        _shown = true;
        _menu.OpenOverMouseScreenPosition();
    }

    internal static bool Populate(SimpleRadialMenu menu, ChangelingForm[] open,
        IReadOnlyDictionary<string, Entity<ActionComponent>> actions, Action<EntityUid> trigger, TimeSpan ultimateReady,
        Func<SpriteSpecifier, Texture>? textureResolver = null)
    {
        var prototypes = IoCManager.Resolve<IPrototypeManager>();
        var components = IoCManager.Resolve<IComponentFactory>();
        var forms = prototypes.EnumeratePrototypes<ChangelingFormPrototype>().ToDictionary(g => g.Form);
        var options = new List<RadialMenuOptionBase>();
        foreach (var gene in open)
        {
            var key = gene.ToString().ToLowerInvariant();
            var skin = ChangelingGenomeBoundUserInterface.GetSkin(key);
            var skills = new List<RadialMenuOptionBase>();
            foreach (var proto in ChangelingSkills.Abilities(forms[gene]))
            {
                if (!actions.TryGetValue(proto.Id, out var action))
                    continue;

                var meta = prototypes.Index(proto);
                var until = ChangelingSkills.UltimateCost(proto.Id) > 0 ? ultimateReady : TimeSpan.Zero;
                var hint = AbilityReadout.Tooltip(meta, components);
                skills.Add(new RadialMenuActionOption<EntityUid>(trigger, action.Owner)
                {
                    IconSpecifier = RadialMenuIconSpecifier.With(action.Comp.Toggled && action.Comp.IconOn != null
                        ? action.Comp.IconOn : action.Comp.Icon),
                    Order = skills.Count,
                    Overlay = new ChangelingClock(until, true, Loc.GetString($"changeling-short-{proto.Id}"), skin.Ink)
                        { Action = action.Comp, Skill = action.Owner },
                    ToolTip = hint,
                    CreateTooltip = () => AbilityReadout.Card(hint),
                    BackgroundColor = action.Comp.Toggled ? skin.Edge : skin.Surface.WithAlpha(0.96f),
                    HoverBackgroundColor = skin.Edge,
                });
            }

            if (skills.Count == 0)
                continue;
            if (open.Length == 1)
            {
                options.AddRange(skills);
                continue;
            }
            options.Add(new RadialMenuNestedLayerOption(skills)
            {
                IconSpecifier = RadialMenuIconSpecifier.With(new SpriteSpecifier.Rsi(
                    new("_DeadSpace/Changeling/actions.rsi"), $"form_{key}")),
                ToolTip = Loc.GetString($"changeling-form-{key}") + "\n" + Loc.GetString($"changeling-genome-focus-{key}"),
                Order = (int) gene,
                Overlay = new ChangelingClock(default, true, Loc.GetString($"changeling-form-{key}"), skin.Ink),
                BackgroundColor = skin.Surface.WithAlpha(0.96f),
                HoverBackgroundColor = skin.Edge,
            });
        }
        if (options.Count == 0)
            return false;

        menu.SetButtons(options, new SimpleRadialMenuSettings { NativeIconSize = true, TextureResolver = textureResolver });
        return true;
    }
}
