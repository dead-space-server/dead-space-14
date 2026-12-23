// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Actions;
using Content.Shared.DeadSpace.Vampire;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    private float GetBloodCost(Entity<VampireComponent> caster, BaseActionEvent? action) =>
        action switch
        {
            VampireSelfInvocationEvent invocation => InvocationCost(caster, invocation.Spell),
            VampireTargetInvocationEvent invocation => InvocationCost(caster, invocation.Spell),
            VampireWorldInvocationEvent invocation => InvocationCost(caster, invocation.Spell),
            VampireRiteActionEvent rite => RiteCost(rite.Rite),
            VampireMendActionEvent => 7f,
            VampireStrikeActionEvent => 5f,
            VampireBloodHexActionEvent => RitualCost(caster.Comp, 9f),
            VampireObfuscateActionEvent => 7.5f,
            VampireShadowStepActionEvent or VampireRushActionEvent => 4.5f,
            VampireHeartbeatActionEvent => 3.5f,
            VampireFrenzyActionEvent => 8.5f,
            VampireBrandActionEvent => RitualCost(caster.Comp, 3.5f),
            VampireWardActionEvent => RitualCost(caster.Comp, 9.5f),
            _ => 0f,
        };

    private void RefreshBloodCost(Entity<VampireComponent> caster, EntityUid action)
    {
        if (!TryComp<VampireActionComponent>(action, out var blood))
            return;

        var cost = GetBloodCost(caster, _actions.GetEvent(action));
        if (blood.BloodCost == cost)
            return;

        blood.BloodCost = cost;
        Dirty(action, blood);
    }
}
