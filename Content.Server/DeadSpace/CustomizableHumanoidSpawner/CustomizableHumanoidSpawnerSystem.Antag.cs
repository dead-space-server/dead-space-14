// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Antag;
using Content.Server.Antag.Components;
using Content.Server.DeadSpace.AntagGearSelector;
using Content.Shared.Clothing;
using Content.Shared.DeadSpace.CustomizableHumanoidSpawner;
using Content.Shared.Roles;

namespace Content.Server.DeadSpace.CustomizableHumanoidSpawner;

public sealed partial class CustomizableHumanoidSpawnerSystem
{
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private LoadoutSystem _loadout = default!;
    [Dependency] private MetaDataSystem _metadata = default!;
    [Dependency] private SharedRoleSystem _roles = default!;

    /// <summary>The antagonist of the spawner as its game rule describes them. Null if it is not set or not found.</summary>
    public SpawnerAntag? GetAntag(CustomizableHumanoidSpawnerComponent comp)
    {
        if (comp.AntagRule is not { } ruleId || comp.AntagRole is not { } role)
            return null;

        if (!_prototypeManager.TryIndex(ruleId, out var rule) ||
            !rule.TryComp<AntagSelectionComponent>(out var selection, EntityManager.ComponentFactory))
        {
            Log.Error($"No antagonist rule {ruleId} for a customizable spawner.");
            return null;
        }

        AntagSelectionDefinition? found = null;
        foreach (var candidate in selection.Definitions)
        {
            if (!candidate.PrefRoles.Contains(role))
                continue;

            found = candidate;
            break;
        }

        if (found is not { } definition)
        {
            Log.Error($"Rule {ruleId} has no role {role} for a customizable spawner.");
            return null;
        }

        AntagGearSelectorEntry? gear = null;
        AntagGearSelectorEntry? perk = null;
        if (rule.TryComp<AntagGearSelectorComponent>(out var selector, EntityManager.ComponentFactory) &&
            AntagGearSelectorSystem.GearFor(selector, [role]) is { } choices)
        {
            gear = choices.Find(entry => entry.Name == comp.AntagGear);
            perk = gear?.Perks.Find(entry => entry.Name == comp.AntagPerk);
            if (gear == null || gear.Perks.Count > 0 && perk == null)
            {
                Log.Error($"Role {role} of rule {ruleId} has no gear {comp.AntagGear} with perk {comp.AntagPerk}.");
                return null;
            }
        }

        return new SpawnerAntag(definition, gear, perk);
    }

    /// <param name="name">The name the player chose. Without it the rule gives a random callsign.</param>
    private void EquipAntag(EntityUid uid, SpawnerAntag antag, string? name)
    {
        EntityManager.AddComponents(uid, antag.Definition.Components);
        if (antag.Gear != null)
            EntityManager.AddComponents(uid, antag.Gear.Components);

        if (antag.Perk != null)
            EntityManager.AddComponents(uid, antag.Perk.Components);

        // After the components: the rule's random callsign is one of them.
        if (name != null)
            _metadata.SetEntityName(uid, name);

        var startingGear = antag.Gear != null ? antag.Gear.StartingGear : antag.Definition.StartingGear;
        var roleLoadout = antag.Definition.RoleLoadout;
        if (antag.Gear != null)
            roleLoadout = antag.Gear.RoleLoadout is { } own ? [own] : null;

        _loadout.Equip(uid, startingGear is { } worn ? [worn] : null, roleLoadout);
    }

    public sealed record SpawnerAntag(
        AntagSelectionDefinition Definition,
        AntagGearSelectorEntry? Gear,
        AntagGearSelectorEntry? Perk);
}
