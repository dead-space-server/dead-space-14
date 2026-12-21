// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Venus;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Components;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Venus;

[RegisterComponent]
public sealed partial class VenusMealComponent : Component;

[RegisterComponent]
public sealed partial class VenusConsumerComponent : Component
{
    public TimeSpan MarkUntil;
    public TimeSpan CoughUntil;
    public TimeSpan NextCough;
}

public sealed partial class VenusMotherSystem
{
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private StatusEffectsSystem _statuses = default!;
    private static readonly EntProtoId Numb = "StatusEffectPainNumbness";
    private static readonly VenusTaste[] Tastes = Enum.GetValues<VenusTaste>();

    private void ShowChoice(EntityUid owner, string key) => _popup.PopupEntity(Loc.GetString(key), owner, owner);

    internal EntityUid BearFruit(Entity<VenusMotherComponent> ent)
    {
        var product = SpawnAtPosition("VenusFruit", Transform(ent).Coordinates);
        if (_solutions.TryGetSolution(product, "food", out var solution, out _))
            _solutions.TryAddReagent(solution.Value, "VenusPulp" + ent.Comp.Taste, 4);
        return product;
    }

    private Solution? Food(EntityUid target) =>
        TryComp<EdibleComponent>(target, out var item) &&
        _solutions.TryGetSolution(target, item.Solution, out _, out var solution) ? solution : null;

    internal bool ContainsPulp(EntityUid target) => Food(target)?.Contents.Any(part =>
        part.Reagent.Prototype.StartsWith("VenusPulp", StringComparison.Ordinal)) == true;

    internal string? Survey(EntityUid target)
    {
        if (IsFamilySample(target))
            return Loc.GetString("venus-sample");
        if (Food(target) is not { } recipe)
            return null;
        var traits = Tastes.Where(taste => recipe.GetTotalPrototypeQuantity("VenusPulp" + taste) > 0)
            .Select(taste => Loc.GetString($"venus-taste-{taste}")).ToArray();
        return traits.Length == 0 ? null : Loc.GetString("venus-sample") + "\n" + string.Join("\n", traits);
    }

    internal void DigestPulp(EntityUid eater, EntityUid food, Solution bite, bool rotten)
    {
        var now = _time.CurTime;
        var consumed = false;
        foreach (var portion in bite.Contents.ToArray())
        {
            var id = portion.Reagent.Prototype;
            if (!id.StartsWith("VenusPulp", StringComparison.Ordinal) ||
                !Enum.TryParse<VenusTaste>(id.AsSpan(9), out var taste))
                continue;
            var dose = bite.RemoveReagent(portion).Float();
            if (dose <= 0 || rotten || CompOrNull<HumanoidAppearanceComponent>(eater)?.Species == "IPC")
                continue;

            consumed = true;
            switch (taste)
            {
                case VenusTaste.Energy:
                    _stamina.TakeStaminaDamage(eater, -12 * dose, visual: false);
                    break;
                case VenusTaste.Sweet:
                    if (TryComp<SatiationComponent>(eater, out var hunger))
                        _satiation.ModifyValue((eater, hunger), SatiationSystem.Hunger, 9 * dose);
                    break;
                case VenusTaste.Relief:
                    _statuses.TryUpdateStatusEffectDuration(eater, Numb, TimeSpan.FromSeconds(15 * dose));
                    break;
                case VenusTaste.Trace:
                    EnsureComp<VenusConsumerComponent>(eater).MarkUntil = now + TimeSpan.FromSeconds(45 * dose);
                    break;
                case VenusTaste.Spores:
                    var effect = EnsureComp<VenusConsumerComponent>(eater);
                    effect.CoughUntil = now + TimeSpan.FromSeconds(15 * dose);
                    break;
            }
        }

        if (consumed && _mother != null && HasComp<VenusMealComponent>(food) &&
            _minds.TryGetMind(eater, out var mind, out _) && mind != _founder && _mobs.IsAlive(eater))
            _meals.Add(mind);
    }

    private void UpdateConsumers()
    {
        var query = EntityQueryEnumerator<VenusConsumerComponent>();
        while (query.MoveNext(out var eater, out var effect))
        {
            if (effect.MarkUntil <= _time.CurTime && effect.CoughUntil <= _time.CurTime)
            {
                RemCompDeferred<VenusConsumerComponent>(eater);
                continue;
            }
            if (effect.CoughUntil <= _time.CurTime || effect.NextCough > _time.CurTime || !_mobs.IsAlive(eater))
                continue;

            effect.NextCough = _time.CurTime + TimeSpan.FromSeconds(10);
            _popup.PopupEntity(Loc.GetString("venus-cough", ("name", Name(eater))), eater);
            if (CompOrNull<InternalsComponent>(eater)?.BreathTools.Count > 0)
                continue;
            SpawnAtPosition("VenusPollen", Transform(eater).Coordinates);
            foreach (var hit in _lookup.GetEntitiesInRange<MobStateComponent>(Transform(eater).Coordinates, 1.6f))
            {
                if (hit.Owner == eater || !TryComp<InternalsComponent>(hit, out var lungs) ||
                    lungs.BreathTools.Count != 0 || HasComp<VenusServantComponent>(hit) ||
                    !_reach.InRangeUnobstructed(eater, hit.Owner, 1.6f))
                    continue;
                _stamina.TakeStaminaDamage(hit.Owner, 8, visual: false);
            }
        }
    }
}
