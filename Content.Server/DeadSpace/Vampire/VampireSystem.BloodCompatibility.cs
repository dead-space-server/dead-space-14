// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Chemistry.Reagent;
using Content.Shared.Body.Components;
using Content.Shared.Humanoid;
using Content.Shared.Silicons.Borgs.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Vampire;

public sealed partial class VampireSystem
{
    private enum DonorBlood : byte
    {
        Unusable,
        Compatible,
        Bark,
        Acidic,
    }

    private static readonly ProtoId<ReagentPrototype> AcidicBlood = "AcidicBlood";
    private static readonly ProtoId<ReagentPrototype> SapBlood = "Sap";
    private static readonly ProtoId<ReagentPrototype> SlimeBlood = "Slime";

    private DonorBlood GetDonorBlood(EntityUid target)
    {
        var species = TryComp<HumanoidAppearanceComponent>(target, out var appearance) ? appearance.Species.Id : null;
        if (species == "Diona")
            return DonorBlood.Bark;

        if (species is "SlimePerson" or "IPC" || HasComp<BorgChassisComponent>(target) ||
            !TryComp<BloodstreamComponent>(target, out var blood) || !blood.AllowBloodLevelModification)
            return DonorBlood.Unusable;

        if (species == "Xenomorph")
            return DonorBlood.Acidic;

        var compatibility = blood.BloodReferenceSolution.Volume > 0 ? DonorBlood.Compatible : DonorBlood.Unusable;
        foreach (var (reagent, _) in blood.BloodReferenceSolution.Contents)
        {
            if (reagent.Prototype == AcidicBlood.Id)
                return DonorBlood.Acidic;
            if (reagent.Prototype == SapBlood.Id)
                compatibility = DonorBlood.Bark;
            else if (reagent.Prototype == SlimeBlood.Id && compatibility == DonorBlood.Compatible)
                compatibility = DonorBlood.Unusable;
        }

        return compatibility;
    }

    private bool HasCompatibleBlood(EntityUid target) => GetDonorBlood(target) == DonorBlood.Compatible;

    private bool CheckBloodSpellTarget(Entity<VampireComponent> caster, EntityUid target)
    {
        if (HasCompatibleBlood(target))
            return true;

        _popup.PopupEntity(Loc.GetString("vampire-blood-incompatible-spell"), caster, caster);
        return false;
    }
}
