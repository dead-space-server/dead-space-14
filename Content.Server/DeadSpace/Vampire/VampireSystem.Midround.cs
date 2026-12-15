// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Actions.Components;
using Content.Shared.DeadSpace.Vampire;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    private void PrepareDiscipline(VampireComponent vampire, EntityUid action)
    {
        if (!vampire.MidroundElder)
            return;

        if (TryComp<ActionComponent>(action, out var discipline) && discipline.UseDelay is { } delay &&
            MetaData(action).EntityPrototype?.ID is not ("ActionVampireBloodCompass" or "ActionVampireBloodForm"))
            _actions.SetUseDelay(action, delay / vampire.PowerMultiplier);

        if (TryComp<VampireActionComponent>(action, out var tuning) &&
            _actions.GetEvent(action) is not (VampireRiteActionEvent or VampireFeedActionEvent))
        {
            tuning.RangeMultiplier = vampire.PowerMultiplier;
            Dirty(action, tuning);
        }
    }

    private static VampireInvocation ScaleInvocation(VampireComponent vampire, VampireInvocation spell)
    {
        if (!vampire.MidroundElder)
            return spell;

        var power = vampire.PowerMultiplier;
        return new VampireInvocation
        {
            Effect = spell.Effect,
            Blood = spell.Blood,
            Magnitude = spell.Effect == VampireEffect.Haste
                ? 1f + (spell.Magnitude - 1f) * power
                : spell.Magnitude * power,
            Seconds = spell.Effect == VampireEffect.Recall ? spell.Seconds / power : spell.Seconds * power,
            Range = spell.Range * power,
            Overt = spell.Overt,
            RequiresCompatibleBlood = spell.RequiresCompatibleBlood,
        };
    }
}
