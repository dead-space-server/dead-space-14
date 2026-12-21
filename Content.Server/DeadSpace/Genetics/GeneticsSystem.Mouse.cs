// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Ghost.Roles.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.RatKing;
using Content.Shared.Roles.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Genetics;

[RegisterComponent]
public sealed partial class GeneticHulkMouseComponent : Component
{
    public bool? StationAligned;
}

public sealed partial class GeneticsSystem
{
    private static readonly ProtoId<NpcFactionPrototype> StationFaction = "NanoTrasen";
    private static readonly ProtoId<NpcFactionPrototype> HostileMouseFaction = "SimpleHostile";
    private static readonly EntProtoId<MindRoleComponent> RogueMouseRole = "MindRoleGeneticsRogueMouse";
    private static readonly EntProtoId<MindRoleComponent> StationMouseRole = "MindRoleGeneticsStationMouse";
    private static readonly EntProtoId<MindRoleComponent> OrdinaryMouseRole = "MindRoleGhostRoleFreeAgentHarmless";

    [Dependency] private NpcFactionSystem _geneticFactions = default!;

    private void OnHulkMouseSpawn(Entity<GeneticHulkMouseComponent> mouse, ref MapInitEvent args)
    {
        RemComp<RatKingComponent>(mouse);
    }

    private void SyncMouseAllegiance(EntityUid patient, GenomeComponent genome)
    {
        if (!TryComp<GeneticHulkMouseComponent>(patient, out var mouse))
            return;

        var stationAligned = genome.Phenotypes.Contains("GeneticsStationBond");
        if (mouse.StationAligned == stationAligned)
            return;

        mouse.StationAligned = stationAligned;
        _geneticFactions.RemoveFaction(patient, stationAligned ? HostileMouseFaction : StationFaction);
        _geneticFactions.AddFaction(patient, stationAligned ? StationFaction : HostileMouseFaction);
        var role = stationAligned ? StationMouseRole : RogueMouseRole;

        if (TryComp<GhostRoleComponent>(patient, out var ghostRole))
        {
            ghostRole.MindRoles = [role.Id];
            ghostRole.RoleName = stationAligned ? "genetics-station-mouse-name" : "genetics-rogue-mouse-name";
            ghostRole.RoleDescription = stationAligned ? "genetics-station-mouse-desc" : "genetics-rogue-mouse-desc";
            ghostRole.RoleRules = stationAligned ? "ghost-role-information-nonantagonist-rules" : "ghost-role-information-antagonist-rules";
        }

        if (_cranialMind.TryGetMind(patient, out var mindId, out var mind))
        {
            bool HasRole(EntProtoId<MindRoleComponent> id) =>
                mind.MindRoleContainer.ContainedEntities.Any(uid => MetaData(uid).EntityPrototype?.ID == id.Id);

            var opposite = stationAligned ? RogueMouseRole : StationMouseRole;
            if (HasRole(OrdinaryMouseRole))
                _resonanceRoles.MindRemoveRole((mindId, mind), OrdinaryMouseRole);
            if (HasRole(opposite))
                _resonanceRoles.MindRemoveRole((mindId, mind), opposite);
            if (!HasRole(role))
                _resonanceRoles.MindAddRole(mindId, role, mind, silent: true);
        }

        if (stationAligned)
            _popup.PopupEntity(Loc.GetString("genetics-station-mouse-manifest"), patient, patient);
    }
}
