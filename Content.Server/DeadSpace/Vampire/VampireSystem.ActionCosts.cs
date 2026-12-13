// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Vampire;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    private void RefreshBloodCost(Entity<VampireComponent> caster, EntityUid action)
    {
        if (!TryComp<VampireActionComponent>(action, out var blood))
            return;

        var cost = _actions.GetEvent(action) switch
        {
            VampireSelfInvocationEvent invocation => InvocationCost(caster, invocation.Spell),
            VampireTargetInvocationEvent invocation => InvocationCost(caster, invocation.Spell),
            VampireWorldInvocationEvent invocation => InvocationCost(caster, invocation.Spell),
            VampireRiteActionEvent rite => RiteCost(rite.Rite),
            VampireMendActionEvent => 14,
            VampireStrikeActionEvent => 10,
            VampireBloodHexActionEvent => RitualCost(caster.Comp, 18),
            VampireObfuscateActionEvent => 15,
            VampireShadowStepActionEvent or VampireRushActionEvent => 9,
            VampireHeartbeatActionEvent => 7,
            VampireFrenzyActionEvent => 17,
            VampireBrandActionEvent => RitualCost(caster.Comp, 7),
            VampireWardActionEvent => RitualCost(caster.Comp, 19),
            _ => 0,
        };

        if (blood.BloodCost == cost)
            return;

        blood.BloodCost = cost;
        Dirty(action, blood);
    }
}
