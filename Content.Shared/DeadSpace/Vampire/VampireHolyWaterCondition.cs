// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.EntityConditions;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Vampire;

public sealed partial class VampireHolyWaterConditionSystem : EntityConditionSystem<VampireVitalsComponent, VampireHolyWaterCondition>
{
    protected override void Condition(Entity<VampireVitalsComponent> entity, ref EntityConditionEvent<VampireHolyWaterCondition> args)
    {
        args.Result = true;
    }
}

public sealed partial class VampireHolyWaterCondition : EntityConditionBase<VampireHolyWaterCondition>
{
    public override string EntityConditionGuidebookText(IPrototypeManager prototype) =>
        Loc.GetString("vampire-holy-water-condition");
}
