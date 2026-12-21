// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Ghost.Roles.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Languages.Components;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.Player;

namespace Content.Server.DeadSpace.Genetics;

[RegisterComponent]
public sealed partial class GeneticShellComponent : Component;

public sealed partial class GeneticsSystem
{
    private const int BodyCost = 120;

    internal string OrderShell(Entity<GeneticsWorkbenchComponent> lab, GeneticsMessage args)
    {
        if ((lab.Comp.Upgrades & 3) != 3 || args.Buffer < 0 || args.Buffer >= lab.Comp.Records.Length ||
            lab.Comp.Records[args.Buffer] is not { Isolated: null, AnimalForm: null, HasAppearance: true,
                Lineage: GenomeLineage.None } record || record.Species?.Id != "Human")
            return "genetics-shell-needs";

        var order = new TissueOrder("MobHuman", null, "", BodyPartType.Other, Guid.NewGuid(), "Human",
            string.Empty, string.Empty, record.Skin, record);
        if (_incubator.Reserve(lab, BodyCost, order) is { } problem)
            return problem;

        _logs.Add(LogType.Action, LogImpact.High,
            $"{ToPrettyString(args.Actor)} grew a human shell at {ToPrettyString(lab.Owner)} using {BodyCost} biomass");
        return "genetics-shell-start";
    }

    private void FinishShell(EntityUid body, GenomeRecord template)
    {
        var brain = _body.GetBodyOrgans(body).FirstOrDefault(item => HasComp<BrainComponent>(item.Id)).Id;
        if (!brain.IsValid() || !_body.RemoveOrgan(brain))
        {
            QueueDel(body);
            Log.Error("An incubated human body did not have a removable brain.");
            return;
        }

        QueueDel(brain);
        EnsureComp<GeneticShellComponent>(body);
        GetGenome(body).TissueAge = 1;
        ApplyLook(body, template);
        _meta.SetEntityName(body, Loc.GetString("genetics-shell-name"));
        var bag = SpawnAtPosition("BodyBag", Transform(body).Coordinates);
        _meta.SetEntityName(bag, Loc.GetString("genetics-shell-bag"));
        EntityManager.System<SharedEntityStorageSystem>().Insert(body, bag);
    }

    internal bool EligiblePet(EntityUid patient)
    {
        return MetaData(patient).EntityPrototype?.ID is ("MobCorgi" or "MobCat" or "MobFox" or "MobCatKitten" or "MobCorgiPuppy") &&
            _mobs.IsAlive(patient) && !HasComp<ActorComponent>(patient) &&
            !_cranialMind.TryGetMind(patient, out _, out _) && !HasComp<GhostRoleComponent>(patient) &&
            !HasComp<GhostTakeoverAvailableComponent>(patient) && !HasComp<GeneticExposureComponent>(patient);
    }

    internal string AwakenPet(Entity<GeneticsWorkbenchComponent> lab, EntityUid patient, EntityUid user)
    {
        if ((lab.Comp.Upgrades & 1) == 0 || !EligiblePet(patient))
            return "genetics-pet-unavailable";
        if (_incubator.Reserve(lab, 12, null) is { } issue)
            return issue;

        var language = EnsureComp<LanguageComponent>(patient);
        if (language.KnownLanguages.Add("GeneralLanguage"))
            language.CantSpeakLanguages.Add("GeneralLanguage");
        Dirty(patient, language);
        EnsureComp<GhostTakeoverAvailableComponent>(patient);
        var role = new GhostRoleComponent
        {
            RoleName = "genetics-pet-name",
            RoleDescription = "genetics-pet-description",
            RoleRules = "ghost-role-information-nonantagonist-rules",
            MindRoles = [OrdinaryMouseRole.Id],
        };
        AddComp(patient, role);
        _logs.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(user)} awakened {ToPrettyString(patient)}");
        return "genetics-pet-ready";
    }
}
