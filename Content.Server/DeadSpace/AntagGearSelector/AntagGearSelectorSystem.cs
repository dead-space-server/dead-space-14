// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Antag;
using Content.Server.Antag.Components;
using Content.Server.EUI;
using Content.Server.Station.Systems;
using Content.Server.RandomMetadata;
using Content.Server.GameTicking.Rules;
using Content.Server.GameTicking.Rules.Components;
using Content.Server.Humanoid;
using Content.Server.Mind;
using Content.Server.Preferences.Managers;
using Content.Shared.Clothing;
using Content.Shared.DeadSpace.AntagGearSelector;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Preferences;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.AntagGearSelector;

public sealed partial class AntagGearSelectorSystem : EntitySystem
{
    [Dependency] private EuiManager _eui = default!;
    [Dependency] private StationSpawningSystem _stationSpawning = default!;
    [Dependency] private LoadoutSystem _loadout = default!;
    [Dependency] private AntagSelectionSystem _antagSelection = default!;
    [Dependency] private RandomMetadataSystem _randomMetadata = default!;
    [Dependency] private MetaDataSystem _metadata = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private HumanoidAppearanceSystem _humanoid = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private IServerPreferencesManager _preferences = default!;
    [Dependency] private Content.Server.Ghost.Roles.GhostRoleSystem _ghostRoles = default!; // DS14
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;

    private readonly HashSet<EntityUid> _selected = new();
    private readonly Dictionary<EntityUid, PendingSelection> _pending = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<AntagGearSelectorComponent, AntagSelectEntityEvent>(OnSelectEntity,
            before: [typeof(AntagLoadProfileRuleSystem)]);
        SubscribeLocalEvent<AntagGearSelectorComponent, AfterAntagEntitySelectedEvent>(OnAntagSelected);
    }

    private void OnSelectEntity(Entity<AntagGearSelectorComponent> ent, ref AntagSelectEntityEvent args)
    {
        if (args.Handled || args.Session == null || GearFor(ent.Comp, args.AntagRoles) == null)
            return;

        // This controller has no sprite or body. AntagSelection places it at the role spawn marker.
        args.Entity = Spawn(null);
    }

    private void OnAntagSelected(Entity<AntagGearSelectorComponent> ent, ref AfterAntagEntitySelectedEvent args)
    {
        var session = args.Session;
        if (session == null || _selected.Contains(args.EntityUid) ||
            GearFor(ent.Comp, args.Def.PrefRoles) is not { } gear)
            return;

        var deadline = _timing.CurTime + ent.Comp.SelectionTimeout;
        _pending[args.EntityUid] = new PendingSelection(
            session,
            ent.Owner,
            args.Def,
            deadline,
            gear);
        var state = new AntagGearSelectorEuiState(ToOptions(gear), deadline);
        _eui.OpenEui(new AntagGearSelectorEui(this, session, args.EntityUid, ent, state), session);
    }

    /// <summary>
    /// The choices offered to a player picked for any of <paramref name="roles"/>, or null when this rule offers none.
    /// </summary>
    public static List<AntagGearSelectorEntry>? GearFor(AntagGearSelectorComponent selector, IEnumerable<ProtoId<AntagPrototype>> roles)
    {
        foreach (var role in roles)
        {
            if (selector.Roles.Contains(role) && selector.Gear.Count > 0)
                return selector.Gear;

            foreach (var set in selector.Sets)
            {
                if (set.Roles.Contains(role) && set.Gear.Count > 0)
                    return set.Gear;
            }
        }

        return null;
    }

    public AntagGearSelectorEuiState GetState(EntityUid rule)
    {
        if (!TryComp<AntagGearSelectorComponent>(rule, out var selector))
            return new([], _timing.CurTime);

        return new(ToOptions(selector.Gear), _timing.CurTime + selector.SelectionTimeout);
    }

    private List<AntagGearSelectorOption> ToOptions(List<AntagGearSelectorEntry> entries)
    {
        var result = new List<AntagGearSelectorOption>(entries.Count);
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var option = new AntagGearSelectorOption(i, Loc.GetString(entry.Name), Loc.GetString(entry.Description), entry.SpritePrototype.Id)
            {
                Perks = ToPerkOptions(entry.Perks),
            };
            result.Add(option);
        }

        return result;
    }

    private List<AntagGearSelectorPerkOption> ToPerkOptions(List<AntagGearSelectorEntry> entries)
    {
        var result = new List<AntagGearSelectorPerkOption>(entries.Count);
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            result.Add(new AntagGearSelectorPerkOption(
                i,
                Loc.GetString(entry.Name),
                Loc.GetString(entry.Description),
                entry.SpritePrototype.Id));
        }

        return result;
    }

    public bool TryApplySelection(ICommonSession session, EntityUid target, EntityUid rule, int gearIndex, int perkIndex)
    {
        if (_selected.Contains(target) || session.AttachedEntity != target ||
            !HasComp<AntagGearSelectorComponent>(rule) ||
            !_pending.TryGetValue(target, out var pending) ||
            gearIndex < 0 || gearIndex >= pending.Gear.Count ||
            (pending.Gear[gearIndex].Perks.Count > 0 &&
                (perkIndex < 0 || perkIndex >= pending.Gear[gearIndex].Perks.Count)))
            return false;

        _pending.Remove(target);
        var gear = pending.Gear[gearIndex];
        if (!TrySpawnBody(target, pending, gear.Body, out var body))
            return false;

        ApplyEntry(body, gear, session);
        if (gear.Perks.Count > 0)
            ApplyEntry(body, gear.Perks[perkIndex], session);
        if (gear.Briefing is { } briefing)
            _antagSelection.SendBriefing(session, briefing);
        _selected.Add(target);
        _selected.Add(body);
        QueueDel(target);
        return true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var now = _timing.CurTime;
        foreach (var (target, pending) in _pending.ToArray())
        {
            if (now < pending.Deadline)
                continue;

            if (!Exists(target) || !HasComp<AntagGearSelectorComponent>(pending.Rule) ||
                pending.Gear.Count == 0)
            {
                _pending.Remove(target);
                continue;
            }

            var gearIndex = _random.Next(pending.Gear.Count);
            var perks = pending.Gear[gearIndex].Perks;
            var perkIndex = perks.Count == 0 ? -1 : _random.Next(perks.Count);
            TryApplySelection(pending.Session, target, pending.Rule, gearIndex, perkIndex);
        }
    }

    private bool TrySpawnBody(EntityUid controller, PendingSelection pending, EntProtoId? bodyPrototype, out EntityUid body)
    {
        body = default;
        if (!_transform.TryGetMapOrGridCoordinates(controller, out var coordinates) ||
            !_mind.TryGetMind(controller, out var mindId, out var mind))
            return false;

        if (bodyPrototype is { } prototype)
        {
            body = Spawn(prototype, coordinates.Value);
        }
        else
        {
            var profile = _ghostRoles.GetRoleLoadoutProfile(pending.Session) ?? _preferences.GetPreferences(pending.Session.UserId).SelectedCharacter as HumanoidCharacterProfile; // DS14
            profile ??= HumanoidCharacterProfile.RandomWithSpecies();

            // Only the species the rule forbids are replaced, as for its roles without a choice of gear.
            if (!_prototypes.TryIndex<SpeciesPrototype>(profile.Species, out var species))
                species = _prototypes.Index<SpeciesPrototype>(SharedHumanoidAppearanceSystem.DefaultSpecies);

            if (TryComp<AntagLoadProfileRuleComponent>(pending.Rule, out var load) &&
                load.SpeciesOverride is { } replacement &&
                load.SpeciesOverrideBlacklist?.Contains(species.ID) == true)
            {
                species = _prototypes.Index(replacement);
            }

            profile = profile.WithSpecies(species.ID);
            body = Spawn(species.Prototype, coordinates.Value);
            _humanoid.LoadProfile(body, profile);
        }

        EntityManager.AddComponents(body, pending.Definition.Components);
        _mind.TransferTo(mindId, body, true, mind: mind);
        return true;
    }

    private void ApplyEntry(EntityUid target, AntagGearSelectorEntry entry, ICommonSession session)
    {
        EntityManager.AddComponents(target, entry.Components);
        if (TryComp<RandomMetadataComponent>(target, out var random))
        {
            if (random.NameSegments != null)
                _metadata.SetEntityName(target, _randomMetadata.GetRandomFromSegments(random.NameSegments, random.NameFormat));
            if (random.DescriptionSegments != null)
                _metadata.SetEntityDescription(target,
                    _randomMetadata.GetRandomFromSegments(random.DescriptionSegments, random.DescriptionFormat));
        }
        if (entry.StartingGear is { } gear)
            _stationSpawning.EquipStartingGear(target, gear, raiseEvent: false);

        if (entry.RoleLoadout is not { } roleLoadout ||
            !_prototypes.TryIndex(roleLoadout, out RoleLoadoutPrototype? roleLoadoutPrototype))
            return;

        var profile = _ghostRoles.GetRoleLoadoutProfile(session) ?? _preferences.GetPreferences(session.UserId).SelectedCharacter as HumanoidCharacterProfile; // DS14
        if (profile != null && profile.Loadouts.TryGetValue(roleLoadout, out var selectedLoadout))
            _loadout.Equip(target, null, selectedLoadout, roleLoadoutPrototype);
        else
            _loadout.Equip(target, null, [roleLoadout]);
    }

    private sealed record PendingSelection(
        ICommonSession Session,
        EntityUid Rule,
        AntagSelectionDefinition Definition,
        TimeSpan Deadline,
        List<AntagGearSelectorEntry> Gear);
}
