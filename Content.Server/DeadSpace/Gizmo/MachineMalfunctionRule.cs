// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.StationEvents.Events;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.GameTicking.Components;
using Content.Shared.Mind;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Gizmo;

[RegisterComponent, Access(typeof(MachineMalfunctionRule))]
public sealed partial class MachineMalfunctionRuleComponent : Component
{
    [DataField]
    public int BaseCount = 2;

    [DataField]
    public int PerTechEngineer = 2;

    [DataField]
    public int PerEngineer = 1;

    [DataField]
    public int MaxCount = 14;

    [DataField]
    public int? ForcedCount;

    [DataField]
    public ProtoId<JobPrototype> TechEngineer = "TechEngineer";

    [DataField]
    public ProtoId<DepartmentPrototype> Engineering = "Engineering";

    [DataField]
    public SoundSpecifier BreakSound = new SoundCollectionSpecifier("sparks");
}

public sealed class MachineMalfunctionRule : StationEventSystem<MachineMalfunctionRuleComponent>
{
    [Dependency] private readonly MachineMalfunctionSystem _malfunction = default!;
    [Dependency] private readonly SharedJobSystem _jobs = default!;
    [Dependency] private readonly SharedMindSystem _mind = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;

    protected override void Started(EntityUid uid, MachineMalfunctionRuleComponent component, GameRuleComponent gameRule, GameRuleStartedEvent args)
    {
        base.Started(uid, component, gameRule, args);

        if (!TryGetRandomStation(out var station, rule: uid) || StationSystem.GetLargestGrid(station.Value) is not { } grid)
            return;

        var count = component.ForcedCount ?? Count(component);
        var broken = BreakOnGrid(grid, count, component.BreakSound);
        AdminLogManager.Add(LogType.EventStarted, LogImpact.Medium, $"Machine malfunction event broke {broken} machines on {ToPrettyString(grid):grid}");
    }

    private int Count(MachineMalfunctionRuleComponent component)
    {
        _proto.TryIndex(component.Engineering, out var engineering);
        var tech = 0;
        var engineers = 0;
        var query = EntityQueryEnumerator<ActorComponent>();
        while (query.MoveNext(out var mob, out _))
        {
            if (!_mind.TryGetMind(mob, out var mindId, out _) || !_jobs.MindTryGetJobId(mindId, out var job) || job == null)
                continue;

            if (job == component.TechEngineer)
                tech++;
            else if (engineering != null && engineering.Roles.Contains(job.Value))
                engineers++;
        }

        return Math.Min(component.MaxCount, component.BaseCount + tech * component.PerTechEngineer + engineers * component.PerEngineer);
    }

    public int BreakOnGrid(EntityUid grid, int count, SoundSpecifier sound)
    {
        var machines = new List<EntityUid>();
        var query = EntityQueryEnumerator<MalfunctionableComponent, TransformComponent>();
        while (query.MoveNext(out var machine, out _, out var xform))
        {
            if (xform.GridUid == grid && xform.Anchored && !HasComp<MachineMalfunctionComponent>(machine))
                machines.Add(machine);
        }

        RobustRandom.Shuffle(machines);
        var broken = 0;
        foreach (var machine in machines)
        {
            if (broken >= count)
                break;
            if (!_malfunction.Break(machine))
                continue;

            broken++;
            Spawn("EffectSparks", Transform(machine).Coordinates);
            _audio.PlayPvs(sound, machine);
        }

        return broken;
    }
}
