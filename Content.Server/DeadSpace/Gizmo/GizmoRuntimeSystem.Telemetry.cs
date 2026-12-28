// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Globalization;
using System.Linq;
using Content.Server.AlertLevel;
using Content.Server.Anomaly.Components;
using Content.Server.Atmos.Monitor.Components;
using Content.Server.Atmos.Monitor.Systems;
using Content.Server.CrewManifest;
using Content.Server.DeadSpace.Research;
using Content.Server.DeadSpace.Research.Components;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Research.Components;
using Content.Server.Research.Systems;
using Content.Server.Station.Components;
using Content.Server.Station.Systems;
using Content.Server.StationRecords.Systems;
using Content.Shared.Access.Components;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Monitor;
using Content.Shared.CCVar;
using Content.Shared.Clock;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeviceNetwork.Components;
using Content.Shared.Doors.Components;
using Content.Shared.Power;
using Content.Shared.Power.Components;
using Content.Shared.Research.Components;
using Content.Shared.Roles;
using Content.Shared.StationRecords;
using Content.Shared.Wall;
using Content.Shared.Xenoarchaeology.Equipment.Components;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private PowerMonitoringConsoleSystem _gridMonitor = default!;
    [Dependency] private AlertLevelSystem _threat = default!;
    [Dependency] private AtmosDeviceNetworkSystem _airNetwork = default!;
    [Dependency] private AtmosAlarmableSystem _alarmNetwork = default!;
    [Dependency] private ResearchDataSystem _labData = default!;
    [Dependency] private ResearchSystem _labNetwork = default!;
    [Dependency] private StationRecordsSystem _manifest = default!;
    [Dependency] private StationJobsSystem _staffing = default!;

    private static bool FeedAccess(Role role, AccessComponent card) => role switch
    {
        Role.PowerFeed => card.Tags.Contains("Engineering"),
        Role.AirFeed => card.Tags.Contains("Atmospherics") || card.Tags.Contains("Engineering"),
        Role.SecurityFeed => card.Tags.Contains("Security"),
        Role.ScienceFeed => card.Tags.Contains("Research"),
        Role.CrewFeed => card.Tags.Contains("Command") || card.Tags.Contains("HeadOfPersonnel"),
        _ => false,
    };

    private bool AcceptsFeed(Role role, EntityUid target) => role switch
    {
        Role.PowerFeed => HasComp<PowerMonitoringConsoleComponent>(target) || HasComp<ApcComponent>(target),
        Role.AirFeed => HasComp<AirAlarmComponent>(target) || HasComp<AtmosMonitorComponent>(target),
        Role.SecurityFeed => HasComp<DoorComponent>(target) || HasComp<FireAlarmComponent>(target),
        Role.ScienceFeed => HasComp<ResearchServerComponent>(target) || HasComp<ResearchConsoleComponent>(target) ||
            HasComp<ResearchMosaicConsoleComponent>(target) || HasComp<ArtifactAnalyzerComponent>(target) ||
            HasComp<AnomalyVesselComponent>(target) || HasComp<AnomalyGeneratorComponent>(target) ||
            HasComp<ReverseEngineeringComponent>(target) || HasComp<ResearchPointSourceComponent>(target),
        Role.CrewFeed => TryComp<CrewManifestViewerComponent>(target, out var viewer) &&
            (!viewer.Unsecure || _config.GetCVar(CCVars.CrewManifestUnsecure)),
        _ => false,
    };

    private bool PairFeed(Device dev, EntityUid user, EntityUid target)
    {
        if (!Transform(target).Anchored || !_hands.IsHolding(user, dev.Owner))
            return false;
        foreach (var role in dev.Comp.Roles.Keys)
        {
            if (role is < Role.PowerFeed or > Role.CrewFeed || !AcceptsFeed(role, target) ||
                !Module(dev, role, out _))
                continue;
            if (dev.Comp.Operator != user && !_caseAccess.IsOpenFor(Comp<GizmoCaseComponent>(dev), user) ||
                Restricted(dev, "station") || role == Role.CrewFeed && Restricted(dev, "people") ||
                !InReach(user, target) || Authorize(user, target) is not { } permit ||
                !TryComp<AccessComponent>(permit.Card, out var access) || !FeedAccess(role, access))
            {
                _popup.PopupEntity(Loc.GetString("gizmo-feed-denied"), dev, user);
                return true;
            }
            dev.Comp.Feeds[role] = permit;
            _popup.PopupEntity(Loc.GetString("gizmo-feed-linked", ("source", target)), dev, user);
            _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(user):user} connected {ToPrettyString(dev):gizmo} to {ToPrettyString(target):source} for {role}");
            return true;
        }
        return false;
    }

    private bool FeedRoute(Device dev, EntityUid target)
    {
        var here = Transform(dev);
        var there = Transform(target);
        if (!there.Anchored || here.GridUid is not { } grid || grid != there.GridUid || here.MapID != there.MapID)
            return false;
        if (here.Anchored && HasComp<WallMountComponent>(dev))
        {
            if (_interact.InRangeUnobstructed(dev.Owner, target, 1.65f,
                predicate: obstacle => HasComp<WallComponent>(obstacle) && Transform(obstacle).Coordinates.Equals(here.Coordinates)))
                return true;
        }
        else if (InReach(dev, target))
            return true;
        return !Restricted(dev, "radio") && Module(dev, Role.Wireless, out _) && ServerOnGrid(grid);
    }

    private bool Online(EntityUid id) => !TerminatingOrDeleted(id) &&
        (!TryComp<ApcPowerReceiverComponent>(id, out var power) || power.Powered);

    private static V FeedError(string field, string reason) => field == "status" ? new V(reason) : V.Zero;

    private V ReadFeed(Device dev, Role role, int index, string field)
    {
        if (!dev.Comp.Net.LinkedToProcessor(index) || Restricted(dev, "station") ||
            role == Role.CrewFeed && Restricted(dev, "people"))
            return FeedError(field, "denied");
        if (!AccessWorld(dev.Comp))
            return FeedError(field, "busy");
        if (role == Role.ShiftClock)
            return ReadClock(field);
        if (role == Role.SecurityFeed && field == "code")
        {
            if (_station.GetOwningStation(dev.Owner) is not { } station || !TryComp<AlertLevelComponent>(station, out var alert))
                return V.Zero;
            return new V(_threat.GetLevel(station, alert));
        }
        if (!dev.Comp.Feeds.TryGetValue(role, out var grant) || TerminatingOrDeleted(grant.Target) ||
            !AcceptsFeed(role, grant.Target))
            return FeedError(field, "unlinked");
        if (!CanControl(grant) || !TryComp<AccessComponent>(grant.Card, out var card) || !FeedAccess(role, card))
            return FeedError(field, "denied");
        var target = grant.Target;
        if (!FeedRoute(dev, target))
            return FeedError(field, "range");
        if (!Online(target) && !HasComp<DoorComponent>(target))
            return FeedError(field, "offline");
        if (field == "source")
            return new V(Name(target));
        return role switch
        {
            Role.PowerFeed => GridFeed(target, field),
            Role.AirFeed => AirFeed(target, field),
            Role.SecurityFeed => SecurityFeed(target, field),
            Role.ScienceFeed => LabFeed(target, field),
            Role.CrewFeed => CrewFeed(target, field),
            _ => V.Zero,
        };
    }

    private static V FeedState(string field) => field switch
    {
        "ready" => V.One,
        "status" => new V("ok"),
        _ => V.Zero,
    };

    private V ReadClock(string field)
    {
        var shift = _ticker.RoundDuration();
        var clock = shift + (EntityQuery<GlobalTimeManagerComponent>().FirstOrDefault()?.TimeOffset ?? TimeSpan.Zero);
        var remaining = _round.ShuttleTimeLeft;
        return field switch
        {
            "time" => new V(clock.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)),
            "hour" => new V(clock.Hours),
            "minute" => new V(clock.Minutes),
            "second" => new V(clock.Seconds),
            "shift" => new V(Math.Floor(shift.TotalSeconds)),
            "duration" => new V(shift.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)),
            "phase" => new V(ShuttlePhase("")),
            "evac" => Flag(remaining.HasValue),
            "shuttle" => new V(remaining is { } t ? Math.Max(0, Math.Ceiling(t.TotalSeconds)) : -1),
            _ => FeedState(field),
        };
    }

    private V GridFeed(EntityUid id, string field)
    {
        if (TryComp<ApcComponent>(id, out var apc))
        {
            TryComp<PowerNetworkBatteryComponent>(id, out var cell);
            return field switch
            {
                "breaker" => Flag(apc.MainBreakerEnabled),
                "tripped" => Flag(apc.TripFlag),
                "overload" => Flag(apc.TripStartTime.HasValue || apc.TripFlag),
                "load" => new V(cell?.NetworkBattery.LoadingNetworkDemand ?? 0),
                "limit" => new V(apc.MaxLoad),
                "charge" => TryComp<BatteryComponent>(id, out var battery) && battery.MaxCharge > 0
                    ? new V(100 * _battery.GetCharge((id, battery)) / battery.MaxCharge) : V.Zero,
                _ => FeedState(field),
            };
        }

        if (Transform(id).GridUid is not { } grid)
            return FeedError(field, "offline");
        var reading = _gridMonitor.ReadGizmoGrid(grid, _timing.CurTime);
        return field switch
        {
            "generation" => new V(reading?.Generation ?? 0),
            "load" => new V(reading?.Consumption ?? 0),
            "balance" => new V((reading?.Generation ?? 0) - (reading?.Consumption ?? 0)),
            "discharge" => new V(reading?.Discharge ?? 0),
            "apcs" => new V(reading?.Apcs ?? 0),
            "overload" => new V(reading?.Overloaded ?? 0),
            "charge" when reading is { Batteries: > 0 } => new V(reading.Charge / reading.Batteries),
            _ => FeedState(field),
        };
    }

    private readonly Dictionary<(Role, EntityUid), (TimeSpan Until, Dictionary<string, V> Data)> _telemetry = new();
    private TimeSpan _pruneFeeds;

    private V SampleFeed(Role role, EntityUid id, string field, Func<EntityUid, Dictionary<string, V>> sample)
    {
        var now = _timing.CurTime;
        if (_telemetry.TryGetValue((role, id), out var saved) && now < saved.Until)
            return saved.Data.GetValueOrDefault(field, FeedState(field));

        if (now >= _pruneFeeds)
        {
            _pruneFeeds = now + TimeSpan.FromSeconds(2);
            foreach (var (uid, entry) in _telemetry.ToArray())
                if (now >= entry.Until)
                    _telemetry.Remove(uid);
        }
        if (_telemetry.Count >= 256 && !_telemetry.ContainsKey((role, id)) || !SpendGlobal(ref _scansRemaining))
            return FeedError(field, "busy");
        var data = sample(id);
        _telemetry[(role, id)] = (now + TimeSpan.FromSeconds(2), data);
        return data.GetValueOrDefault(field, FeedState(field));
    }

    private static V AlarmLevel(AtmosAlarmType level) => new(level switch
    {
        AtmosAlarmType.Normal => "normal",
        AtmosAlarmType.Warning => "warning",
        AtmosAlarmType.Danger => "danger",
        _ => "unknown",
    });

    private V AirFeed(EntityUid id, string field)
    {
        if (TryComp<AirAlarmComponent>(id, out var air))
        {
            if (!air.CanSync || !HasComp<DeviceNetworkComponent>(id))
                return FeedError(field, "offline");
            if (field == "alarm")
                return AlarmLevel(air.State);
            return SampleFeed(Role.AirFeed, id, field, AirSample);
        }
        if (!TryComp<AtmosMonitorComponent>(id, out var monitor) || !monitor.NetEnabled || monitor.TileGas is not { } gas)
            return FeedError(field, "offline");
        return field switch
        {
            "pressure" => new V(gas.Pressure),
            "temperature" => new V(gas.Temperature - 273.15),
            "oxygen" => new V(gas.TotalMoles > 0 ? 100 * gas.GetMoles(Gas.Oxygen) / gas.TotalMoles : 0),
            "co2" => new V(gas.TotalMoles > 0 ? 100 * gas.GetMoles(Gas.CarbonDioxide) / gas.TotalMoles : 0),
            "alarm" => AlarmLevel(monitor.LastAlarmState),
            "sensors" => V.One,
            _ => FeedState(field),
        };
    }

    private Dictionary<string, V> AirSample(EntityUid id)
    {
        var air = Comp<AirAlarmComponent>(id);
        if (!TryComp<DeviceListComponent>(id, out var links) || !links.IsAllowList || links.Devices.Count > 64)
            return new() { ["ready"] = V.Zero, ["status"] = new V("offline") };
        var grid = Transform(id).GridUid;
        var count = 0;
        double pressure = 0, temperature = 0, oxygen = 0, carbon = 0, total = 0;
        foreach (var target in links.Devices)
        {
            if (!TryComp<AtmosMonitorComponent>(target, out var monitor) || !monitor.NetEnabled ||
                !Online(target) || !Transform(target).Anchored || Transform(target).GridUid != grid ||
                !TryComp<DeviceNetworkComponent>(target, out var endpoint) || endpoint.Address.Length == 0)
                continue;
            if (SpendGlobal(ref _signalsRemaining))
                _airNetwork.Sync(id, endpoint.Address);
            if (monitor.TileGas == null || !air.SensorData.TryGetValue(endpoint.Address, out var sensor))
                continue;
            count++;
            pressure += sensor.Pressure;
            temperature += sensor.Temperature;
            oxygen += sensor.Gases.GetValueOrDefault(Gas.Oxygen);
            carbon += sensor.Gases.GetValueOrDefault(Gas.CarbonDioxide);
            total += sensor.TotalMoles;
        }

        if (count == 0)
            return new() { ["ready"] = V.Zero, ["status"] = new V("no_sensors") };
        return new()
        {
            ["sensors"] = new V(count),
            ["pressure"] = new V(pressure / count),
            ["temperature"] = new V(temperature / count - 273.15),
            ["oxygen"] = new V(total > 0 ? 100 * oxygen / total : 0),
            ["co2"] = new V(total > 0 ? 100 * carbon / total : 0),
        };
    }

    private V SecurityFeed(EntityUid id, string field)
    {
        if (TryComp<DoorComponent>(id, out var door))
        {
            var doorState = door.State;
            return field switch
            {
                "open" => Flag(doorState == DoorState.Open),
                "welded" => Flag(doorState == DoorState.Welded),
                "bolted" => Flag(TryComp<DoorBoltComponent>(id, out var bolts) && bolts.BoltsDown),
                "power" => Flag(Online(id)),
                "state" => new V(doorState.ToString().ToLowerInvariant()),
                _ => FeedState(field),
            };
        }
        if (!TryComp<AtmosAlarmableComponent>(id, out var receiver))
            return FeedError(field, "offline");
        var state = _alarmNetwork.TryGetHighestAlert(id, out var level, receiver) ? level.Value : AtmosAlarmType.Normal;
        return field switch
        {
            "alarm" => AlarmLevel(state),
            "danger" => Flag(state == AtmosAlarmType.Danger),
            _ => FeedState(field),
        };
    }

    private V LabFeed(EntityUid id, string field)
    {
        var now = _timing.CurTime;
        if (TryComp<ArtifactAnalyzerComponent>(id, out var analyzer))
            return field switch
            {
                "loaded" => Flag(analyzer.CurrentArtifact.HasValue),
                "report" => Flag(analyzer.ReadyToPrint),
                _ => FeedState(field),
            };
        if (TryComp<AnomalyGeneratorComponent>(id, out var generator))
            return field switch
            {
                "cooldown" => new V(Math.Max(0, Math.Ceiling((generator.CooldownEndTime - now).TotalSeconds))),
                "busy" => Flag(generator.CooldownEndTime > now),
                _ => FeedState(field),
            };
        if (TryComp<ReverseEngineeringComponent>(id, out var reverse))
            return field == "busy" ? Flag(reverse.FinishTime > now) : FeedState(field);
        if (field == "linked" && TryComp<AnomalyVesselComponent>(id, out var vessel))
            return Flag(vessel.Anomaly is { } anomaly && !TerminatingOrDeleted(anomaly));
        if (TryComp<ResearchPointSourceComponent>(id, out var source))
            return field switch
            {
                "active" => Flag(source.Active),
                "rate" => new V(source.Active ? source.PointsPerSecond : 0),
                _ => FeedState(field),
            };
        if (HasComp<AnomalyVesselComponent>(id))
            return FeedState(field);

        var server = id;
        if (!HasComp<ResearchServerComponent>(id))
        {
            if (!_labNetwork.TryGetClientServer(id, out var connected, out _) ||
                !Online(connected.Value) || Transform(connected.Value).GridUid != Transform(id).GridUid)
                return FeedError(field, "offline");
            server = connected.Value;
        }
        return SampleFeed(Role.ScienceFeed, server, field, LabSample);
    }

    private Dictionary<string, V> LabSample(EntityUid server)
    {
        var data = new Dictionary<string, V>();
        if (TryComp<TechnologyDatabaseComponent>(server, out var database))
        {
            data["unlocked"] = new V(database.UnlockedTechnologies.Count);
            data["recipes"] = new V(database.UnlockedRecipes.Count);
            if (database.UnlockedTechnologies.Count > 0)
                data["last"] = new V(database.UnlockedTechnologies[^1].ToString());
            foreach (var tech in database.UnlockedTechnologies)
                data["tech:" + tech.ToString().ToLowerInvariant()] = V.One;
        }
        if (TryComp<ResearchDataStorageComponent>(server, out var storage))
        {
            data["mode"] = new V("data");
            data["experiments"] = new V(storage.Experiments.Values.Sum(set => set.Count));
            double total = 0;
            foreach (var (key, count) in _labData.GetAvailable(server))
            {
                data["data:" + key.ToString().ToLowerInvariant()] = new V(count);
                total += count;
            }
            data["data"] = new V(total);
        }
        else
        {
            data["mode"] = new V("points");
            data["points"] = new V(Comp<ResearchServerComponent>(server).Points);
        }
        return data;
    }

    private V CrewFeed(EntityUid id, string field)
    {
        if (_station.GetOwningStation(id) is not { } station || !HasComp<StationRecordsComponent>(station))
            return FeedError(field, "offline");
        return SampleFeed(Role.CrewFeed, station, field, ManifestSample);
    }

    private Dictionary<string, V> ManifestSample(EntityUid station)
    {
        var data = new Dictionary<string, V>();
        var byJob = new Dictionary<string, int>();
        var total = 0;
        foreach (var (_, record) in _manifest.GetRecordsOfType<GeneralStationRecord>(station))
        {
            total++;
            byJob[record.JobPrototype] = byJob.GetValueOrDefault(record.JobPrototype) + 1;
        }
        data["total"] = new V(total);
        var jobs = TryComp<StationJobsComponent>(station, out var assigned) ? _staffing.GetJobs(station, assigned) : null;
        foreach (var department in _proto.EnumeratePrototypes<DepartmentPrototype>())
        {
            var members = 0;
            var vacant = 0;
            var unlimited = false;
            foreach (var role in department.Roles)
            {
                members += byJob.GetValueOrDefault(role.ToString());
                if (jobs == null || !jobs.TryGetValue(role, out var available))
                    continue;
                if (available == null)
                    unlimited = true;
                else
                    vacant += Math.Max(0, available.Value);
            }
            var key = department.ID.ToLowerInvariant();
            data["count:" + key] = new V(members);
            data["vacant:" + key] = new V(vacant);
            data["unlimited:" + key] = Flag(unlimited);
            if (!unlimited && members + vacant > 0)
                data["fill:" + key] = new V(100d * members / (members + vacant));
        }
        return data;
    }
}
