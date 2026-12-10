using System.Linq;
using Content.Server.Antag.Components;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Ghost.Roles.Events;
using Content.Server.Preferences.Managers;
using Content.Shared.Ghost;
using Content.Shared.Ghost.Roles.Components;
using Content.Shared.Mind.Components;
using Content.Shared.Preferences;
using Robust.Shared.Enums;
using Robust.Shared.Log;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server.Ghost.Roles;

public sealed partial class GhostRoleSystem
{
    [Dependency] private IServerPreferencesManager _preferences = default!;

    private readonly Dictionary<NetUserId, int> _ghostRoleCharacters = new();

    public void SelectGhostRoleCharacter(ICommonSession player, int characterIndex)
    {
        _ghostRoleCharacters[player.UserId] = characterIndex;
    }

    public HumanoidCharacterProfile? GetGhostRoleCharacter(ICommonSession? session)
    {
        if (session == null || !_ghostRoleCharacters.TryGetValue(session.UserId, out var index))
            return null;

        if (_preferences.GetPreferences(session.UserId).Characters.GetValueOrDefault(index) is not HumanoidCharacterProfile profile)
            return null;

        return profile;
    }

    public HumanoidCharacterProfile? GetRoleLoadoutProfile(ICommonSession? session)
    {
        if (session == null)
            return null;

        if (session.AttachedEntity is { } attached && HasComp<GhostComponent>(attached))
        {
            var picked = GetGhostRoleCharacter(session);
            if (picked != null)
                return picked;
        }

        return _preferences.GetPreferences(session.UserId).SelectedCharacter as HumanoidCharacterProfile;
    }

    private string GetTakeoverFailureReason(ICommonSession player, uint identifier)
    {
        var who = $"{player.Name} ({player.Status})";

        if (player.Status != SessionStatus.InGame)
            return $"candidate {who} rejected: session is not InGame";

        if (player.AttachedEntity == null)
            return $"candidate {who} rejected: has no attached entity";

        if (!HasComp<GhostComponent>(player.AttachedEntity))
            return $"candidate {who} rejected: attached entity {ToPrettyString(player.AttachedEntity.Value)} is not a ghost";

        if (_prison.IsUserPrisoner(player.UserId))
            return $"candidate {who} rejected: prison-bound user";

        if (!_ghostRoles.TryGetValue(identifier, out var role))
            return $"candidate {who} rejected: role {identifier} is not registered";

        var spawnerInfo = string.Empty;
        if (TryComp(role.Owner, out Content.Server.Antag.Components.GhostRoleAntagSpawnerComponent? antagSpawner))
        {
            var rule = antagSpawner.Rule;
            var ruleAlive = rule is { } r && Exists(r) && HasComp<Content.Server.Antag.Components.AntagSelectionComponent>(r);
            spawnerInfo = $", antag spawner: rule={rule?.ToString() ?? "null"} valid={ruleAlive}, definition={(antagSpawner.Definition != null ? "set" : "null")}";
        }

        spawnerInfo += $", takeover component={(HasComp<GhostTakeoverAvailableComponent>(role.Owner) ? "GhostTakeoverAvailable" : HasComp<GhostRoleMobSpawnerComponent>(role.Owner) ? "GhostRoleMobSpawner" : "none")}";
        spawnerInfo += $", paused={MetaData(role.Owner).EntityPaused}, taken={role.Comp.Taken}, hasMind={(TryComp<MindContainerComponent>(role.Owner, out var mindComp) && mindComp.HasMind)}";

        var availability = new GhostRoleAvailabilityEvent(player);
        RaiseLocalEvent(role.Owner, availability);
        spawnerInfo += $", terminating={TerminatingOrDeleted(role.Owner)}, map={Transform(role.Owner).MapID}, availabilityCancelled={availability.Cancelled}";

        return $"candidate {who} rejected by takeover checks: entity={ToPrettyString(role.Owner)}{spawnerInfo}";
    }
}
