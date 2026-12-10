using Content.Server.Access.Systems;
using Content.Server.Station.Systems;
using Content.Server.StationRecords.Systems;
using Content.Shared.Access;
using Content.Shared.Access.Systems;
using Content.Server.Objectives.Systems;
using Content.Shared.DeadSpace.Ninja.Components;
using Content.Shared.DeadSpace.Ninja.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Inventory;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Content.Shared.Station.Components;
using Content.Shared.StationRecords;
using Robust.Server.Player;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Ninja.Systems;

public sealed partial class MixJobHackerSystem : SharedMixJobHackerSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedAccessSystem _access = default!;
    [Dependency] private IdCardSystem _idCard = default!;
    [Dependency] private SharedJobStatusSystem _jobStatus = default!;
    [Dependency] private StationRecordsSystem _records = default!;
    [Dependency] private CodeConditionSystem _codeCondition = default!;
    [Dependency] private Content.Server.DeadSpace.CentComm.GameRuleStationSystem _ruleStation = default!;
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MixJobHackerComponent, MixJobDoAfterEvent>(OnDoAfter);
        SubscribeLocalEvent<MixJobHackerComponent, DoAfterAttemptEvent<MixJobDoAfterEvent>>(OnDoAfterAttempt);
    }

    private void OnDoAfter(EntityUid uid, MixJobHackerComponent comp, MixJobDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target == null)
            return;
        args.Handled = true;

        var station = _station.GetOwningStation(args.Target.Value);

        if (station is { } owningStation && MixJobsOnStation(owningStation, comp, args.User))
        {
            _ruleStation.Announce(
                uid,
                Loc.GetString(comp.Announcement),
                playSound: true,
                colorOverride: Color.Red);
        }

        _codeCondition.SetCompleted(args.User, comp.MixJobHackerObjective);

        RemComp<MixJobHackerComponent>(uid);
    }

    private bool MixJobsOnStation(EntityUid station, MixJobHackerComponent comp, EntityUid user)
    {
        if (comp.WhitelistJobs.Count == 0)
            return false;

        var validJobs = new List<JobPrototype>();

        foreach (var jobId in comp.WhitelistJobs)
        {
            if (_proto.TryIndex(jobId, out var job))
                validJobs.Add(job);
        }

        if (validJobs.Count == 0)
            return false;

        var affectedPlayers = 0;

        foreach (var session in Filter.GetAllPlayers(_player))
        {
            var entity = session.AttachedEntity;

            if (entity is not { } target || Deleted(target) || target == user)
                continue;

            if (Transform(target).GridUid is not { } gridUid
                || !TryComp<StationMemberComponent>(gridUid, out var stationMember)
                || stationMember.Station != station)
                continue;

            if (!_inventory.TryGetSlotEntity(target, "id", out var idSlotUid)
                || !_idCard.TryGetIdCard(idSlotUid.Value, out var card))
                continue;

            var newJob = _random.Pick(validJobs);

            _idCard.TryChangeJobTitle(card.Owner, newJob.LocalizedName, card.Comp);

            if (_proto.Resolve(newJob.Icon, out var jobIcon))
                _idCard.TryChangeJobIcon(card.Owner, jobIcon, card.Comp);

            _idCard.TryChangeJobDepartment(card.Owner, newJob, card.Comp);

            card.Comp.JobPrototype = newJob.ID;
            Dirty(card.Owner, card.Comp);

            if (_random.Prob(comp.ChangeAccessProb))
                ReplaceJobAccesses(card.Owner, newJob, comp.WhitelistAccesses);

            UpdateStationRecord(card.Owner, newJob);
            _jobStatus.UpdateStatus(target);

            affectedPlayers++;
        }

        return affectedPlayers > 0;
    }

    private void ReplaceJobAccesses(EntityUid cardId, JobPrototype newJob, IEnumerable<ProtoId<AccessLevelPrototype>> whitelist)
    {
        var newAccesses = GetJobAccesses(newJob);
        newAccesses.IntersectWith(whitelist);

        _access.TrySetTags(cardId, newAccesses);
    }

    private HashSet<ProtoId<AccessLevelPrototype>> GetJobAccesses(JobPrototype job)
    {
        var accesses = new HashSet<ProtoId<AccessLevelPrototype>>(job.Access);
        foreach (var group in job.AccessGroups)
        {
            if (_proto.TryIndex(group, out var prototype))
                accesses.UnionWith(prototype.Tags);
        }

        return accesses;
    }

    private void UpdateStationRecord(EntityUid cardId, JobPrototype job)
    {
        if (!TryComp<StationRecordKeyStorageComponent>(cardId, out var keyStorage)
            || keyStorage.Key is not { } key
            || !_records.TryGetRecord<GeneralStationRecord>(key, out var record))
            return;

        record.JobTitle = job.LocalizedName;
        record.JobPrototype = job.ID;
        record.JobIcon = job.Icon;
        _records.Synchronize(key);
    }

    private void OnDoAfterAttempt(Entity<MixJobHackerComponent> uid, ref DoAfterAttemptEvent<MixJobDoAfterEvent> args)
    {
        var comp = uid.Comp;
        var doAfter = args.DoAfter;

        if (comp.ActiveDoAfter != doAfter.Id)
        {
            comp.ActiveDoAfter = doAfter.Id;
            comp.TriggeredStages = 0;
        }

        var duration = Math.Max(doAfter.Args.Delay.TotalSeconds, 0.1);
        var progress = Math.Clamp((_timing.CurTime - doAfter.StartTime).TotalSeconds / duration, 0d, 1d);

        if (progress >= 0.25 && (comp.TriggeredStages & 1) == 0)
        {
            comp.TriggeredStages |= 1;
            SpawnSparkEffect(doAfter.Args.Target, doAfter.Args.User, comp.SparksEffectPrototype);
        }

        if (progress >= 0.5 && (comp.TriggeredStages & 2) == 0)
        {
            comp.TriggeredStages |= 2;
            if (comp.HalfwayPopup is { } popup)
                _popup.PopupEntity(Loc.GetString(popup), doAfter.Args.Target ?? doAfter.Args.User, PopupType.LargeCaution);
        }

        if (progress >= 0.75 && (comp.TriggeredStages & 4) == 0)
        {
            comp.TriggeredStages |= 4;
            SpawnSparkEffect(doAfter.Args.Target, doAfter.Args.User, comp.SparksEffectPrototype);
        }
    }

    private void SpawnSparkEffect(EntityUid? target, EntityUid user, EntProtoId effect)
    {
        var coords = target is { } targetUid && !Deleted(targetUid)
            ? Transform(targetUid).Coordinates
            : Transform(user).Coordinates;

        SpawnAtPosition(effect, coords);
    }
}
