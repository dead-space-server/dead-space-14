// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Chat.Systems;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Server.Station.Components;
using Content.Server.Station.Systems;
using Content.Server.StationEvents.Components;
using Content.Shared.DeadSpace.Lavaland.ChromiteCaves;
using Content.Shared.GameTicking.Components;
using Content.Shared.Station.Components;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.CentComm;

/// <summary>Keeps station-event effects and announcements on the same station map.</summary>
public sealed partial class GameRuleStationSystem : EntitySystem
{
    [Dependency] private StationSystem _station = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ChatSystem _chat = default!;

    public EntityUid? GetTargetStation(EntityUid rule)
    {
        return CompOrNull<GameRuleTargetStationComponent>(rule)?.Station;
    }

    public void EnsureEventTarget(EntityUid rule)
    {
        if (!HasComp<StationEventComponent>(rule) || HasComp<GameRuleTargetStationComponent>(rule))
            return;

        var stations = new List<EntityUid>();
        var query = EntityQueryEnumerator<StationEventEligibleComponent, StationDataComponent>();
        while (query.MoveNext(out var station, out _, out _))
        {
            if (GetStationMap(station) != null)
                stations.Add(station);
        }
        if (stations.Count > 0)
            EnsureComp<GameRuleTargetStationComponent>(rule).Station = _random.Pick(stations);
    }

    public bool IsCentCommRule(EntityUid rule)
    {
        return HasComp<CentCommStationComponent>(GetTargetStation(rule));
    }

    public bool IsTarget(EntityUid rule, EntityUid entity)
    {
        if (!TryComp(entity, out TransformComponent? transform))
            return false;

        if (GetTargetStation(rule) is { } target)
            return GetStationMap(target) is { } map && transform.MapID == map;

        var query = EntityQueryEnumerator<CentCommStationComponent>();
        while (query.MoveNext(out var station, out _))
        {
            if (GetStationMap(station) == transform.MapID)
                return false;
        }

        return true;
    }

    private MapId? GetStationMap(EntityUid station)
    {
        return TryComp<StationDataComponent>(station, out var data) &&
               _station.GetLargestGrid((station, data)) is { } grid ? Transform(grid).MapID : null;
    }

    public Filter GetEventPlayers(EntityUid source)
    {
        var filter = Filter.Empty();
        if (GetTargetStation(source) is { } target)
        {
            AddStationCrew(filter, target);
            return filter;
        }

        if (HasComp<StationDataComponent>(source))
        {
            AddStationCrew(filter, source);
            return filter;
        }

        if (!HasComp<GameRuleComponent>(source))
        {
            if (TryComp(source, out TransformComponent? transform) && transform.MapID != MapId.Nullspace)
                filter.AddInMap(transform.MapID);
            return filter;
        }

        return GetStationPlayers();
    }

    public Filter GetStationPlayers()
    {
        // Round-wide modes can affect multiple playable stations, but never CentComm.
        var filter = Filter.Empty();
        var query = EntityQueryEnumerator<StationEventEligibleComponent>();
        while (query.MoveNext(out var station, out _))
        {
            AddStationCrew(filter, station);
        }

        return filter;
    }

    /// <summary>Adds everyone on the station map, on its lavaland and in the caves under it.</summary>
    private void AddStationCrew(Filter filter, EntityUid station)
    {
        if (GetStationMap(station) is { } map)
            filter.AddInMap(map);

        var lavalands = EntityQueryEnumerator<LavalandMapComponent, TransformComponent>();
        while (lavalands.MoveNext(out _, out var lavaland, out var xform))
        {
            if (lavaland.Station == station)
                filter.AddInMap(xform.MapID);
        }

        var caves = EntityQueryEnumerator<LavalandChromiteCavesComponent, TransformComponent>();
        while (caves.MoveNext(out _, out var cave, out var xform))
        {
            if (TryComp<LavalandMapComponent>(cave.LavalandMap, out var lavaland) && lavaland.Station == station)
                filter.AddInMap(xform.MapID);
        }
    }

    public void Announce(
        EntityUid source,
        string message,
        string? sender = null,
        bool playSound = true,
        SoundSpecifier? announcementSound = null,
        Color? colorOverride = null,
        string originalMessage = "",
        string? voice = null,
        bool usePresetTTS = false)
    {
        _chat.DispatchAdminFilteredAnnouncement(GetEventPlayers(source), message,
            sender ?? Loc.GetString("station-event-announcer"), playSound, announcementSound,
            colorOverride, originalMessage, voice, usePresetTTS);
    }
}
