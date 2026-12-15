// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.GameTicking;
using Content.Server.Spawners.Components;
using Content.Server.Spawners.EntitySystems;
using Content.Server.Station.Systems;
using Content.Shared.DeadSpace.Gizmo;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.DeadSpace.Gizmo;

public sealed class JobSpawnFallbackSystem : EntitySystem
{
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly GameTicker _ticker = default!;
    [Dependency] private readonly StationSystem _station = default!;
    [Dependency] private readonly StationSpawningSystem _spawning = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PlayerSpawningEvent>(OnSpawning, before: new[] { typeof(SpawnPointSystem) });
    }

    private void OnSpawning(PlayerSpawningEvent args)
    {
        if (args.SpawnResult != null || args.Job is not { } job || _ticker.RunLevel == GameRunLevel.InRound ||
            !_proto.TryIndex<JobSpawnFallbackPrototype>(job.Id, out var fallback))
            return;

        var own = new List<EntityCoordinates>();
        var other = new List<EntityCoordinates>();
        var query = EntityQueryEnumerator<SpawnPointComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var point, out var xform))
        {
            if (point.SpawnType != SpawnPointType.Job || args.Station != null && _station.GetOwningStation(uid, xform) != args.Station)
                continue;

            if (point.Job == job)
                own.Add(xform.Coordinates);
            else if (point.Job == fallback.Fallback)
                other.Add(xform.Coordinates);
        }

        if (own.Count > 0 || other.Count == 0)
            return;

        args.SpawnResult = _spawning.SpawnPlayerMob(_random.Pick(other), args.Job, args.HumanoidCharacterProfile, args.Station);
    }
}
