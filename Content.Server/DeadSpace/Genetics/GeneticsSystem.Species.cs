// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Body.Components;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.SlimeForm;
using Content.Shared.Humanoid;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    private const string SyndicatBody = "MobCatSyndy";
    private const string SlimeMorphogenesis = "GeneticsSlimeMorphogenesis";

    private static bool ExcludedSpecies(string? id) => id is "IPC" or "SuperSoldier" or "Skeleton" or "Gingerbread";

    private bool GeneticsExcluded(EntityUid entity) =>
        MetaData(entity).EntityPrototype?.ID == SyndicatBody ||
        ExcludedSpecies(CompOrNull<HumanoidAppearanceComponent>(entity)?.Species.Id);

    private bool SupportsGene(EntityUid patient, GeneticTraitPrototype trait)
    {
        var species = CompOrNull<HumanoidAppearanceComponent>(patient)?.Species;
        if (ExcludedSpecies(species?.Id) || trait.SpeciesBound && species != trait.NativeSpecies)
            return false;

        if (trait.Morphogenic && (species == null || IsMorphogenicDonor(patient)))
            return false;

        if (trait.AnimalForms.Length > 0 &&
            (AnimalForm(patient) is not { } form || !Array.Exists(trait.AnimalForms, allowed => allowed.Id == form.ID)))
            return false;

        if (trait.ID == "GeneticsMobileOrgans" && species?.Id != "Human")
            return false;

        if (!trait.NeedsBlood && !trait.NeedsBones)
            return true;

        var rules = species is { } id && _prototypes.TryIndex<LimbSpeciesPrototype>(id.Id, out var found) ? found : null;
        var body = CompOrNull<LimbBodyComponent>(patient);
        var soft = (rules?.Soft ?? body?.Soft) == true;
        var bleeds = rules?.Bleeds ?? body?.Bleeds ?? true;
        return !soft && (!trait.NeedsBlood || bleeds && HasComp<BloodstreamComponent>(patient));
    }

    private void OnSlimeActivation(Entity<GenomeComponent> ent, ref SlimeFormActivationEvent args)
    {
        if (!ent.Comp.Phenotypes.Contains(SlimeMorphogenesis))
        {
            args.Cancelled = true;
            _popup.PopupEntity(Loc.GetString("genetics-slime-disabled"), ent, ent);
        }
    }
}
