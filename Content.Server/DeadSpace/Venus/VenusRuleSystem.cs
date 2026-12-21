// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.GameTicking.Rules;
using Content.Server.Ghost.Roles.Components;
using Content.Shared.Botany.Components;
using Content.Shared.Botany.Systems;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Venus;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.Mind.Components;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Venus;

[RegisterComponent]
public sealed partial class VenusMotherRuleComponent : Component
{
    public EntityUid? Plant;
    public EntityUid? Mother;
}

public sealed partial class VenusRuleSystem : GameRuleSystem<VenusMotherRuleComponent>
{
    [Dependency] private PlantTraySystem _trays = default!;
    [Dependency] private PlantHolderSystem _holders = default!;
    [Dependency] private PlantSystem _plants = default!;
    private bool _spent;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => _spent = false);
        SubscribeLocalEvent<PlantAwakenedEvent>(OnAwakened);
    }

    internal static float Chance(GeneticCropComponent? crop) =>
        crop == null ? 0.02f : crop.Line >= 20 || crop.Secondary >= 20 ? 0.35f :
        crop.Generation >= 3 ? 0.25f : crop.Generation == 2 ? 0.15f : 0.08f;

    private void OnAwakened(ref PlantAwakenedEvent args)
    {
        if (_spent || !Eligible(args.Plant) ||
            !RobustRandom.Prob(Chance(CompOrNull<GeneticCropComponent>(args.Plant))))
            return;

        var rule = GameTicker.AddGameRule("VenusMother");
        var data = Comp<VenusMotherRuleComponent>(rule);
        data.Plant = args.Plant;
        args.Handled = GameTicker.StartGameRule(rule) && data.Mother != null;
    }

    private bool Eligible(EntityUid plant) =>
        !TerminatingOrDeleted(plant) && !EntityManager.IsQueuedForDeletion(plant) &&
        HasComp<PlantComponent>(plant) && HasComp<PlantHolderComponent>(plant) && !_holders.IsDead(plant) &&
        !HasComp<GhostRoleComponent>(plant) && CompOrNull<MindContainerComponent>(plant)?.HasMind != true &&
        _plants.TryGetTray(plant, out var bed) && !HasComp<VenusBedComponent>(bed.Owner) &&
        _trays.TryGetPlant(bed.Owner, out var resident) && resident == plant;

    protected override void Started(EntityUid uid, VenusMotherRuleComponent component, GameRuleComponent gameRule,
        GameRuleStartedEvent args)
    {
        base.Started(uid, component, gameRule, args);
        var selected = component.Plant;
        if (!_spent && selected == null)
        {
            var count = 0;
            var query = EntityQueryEnumerator<PlantTrayComponent>();
            while (query.MoveNext(out var bed, out var tray))
            {
                if (_trays.TryGetPlant((bed, tray), out var plant) && Eligible(plant.Value) &&
                    RobustRandom.Next(++count) == 0)
                    selected = plant;
            }
        }

        if (_spent || selected is not { } target || !Eligible(target) || !_plants.TryGetTray(target, out var holder))
        {
            GameTicker.EndGameRule(uid);
            return;
        }

        _spent = true;
        component.Plant = target;
        component.Mother = EntityManager.System<VenusMotherSystem>().Awaken(holder.Owner, target);
        _plants.RemovePlant(target);
    }
}
