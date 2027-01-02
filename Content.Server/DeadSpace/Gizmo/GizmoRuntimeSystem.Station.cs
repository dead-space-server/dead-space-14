// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Materials;
using Content.Shared.Buckle.Components;
using Content.Shared.Labels.Components;
using Robust.Shared.Maths;
using Robust.Server.GameObjects;
using Content.Server.Atmos.Monitor.Components;
using Content.Server.Cargo.Components;
using Content.Server.Lathe;
using Content.Server.Medical.CrewMonitoring;
using Content.Server.RoundEnd;
using Content.Server.Station.Systems;
using Content.Shared.Access.Components;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.Piping.Binary.Components;
using Content.Shared.Atmos.Piping.Binary.Systems;
using Content.Shared.Atmos.Piping.Trinary.Components;
using Content.Shared.Cargo.Components;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.Disposal.Components;
using Content.Shared.Disposal.Unit;
using Content.Shared.Doors.Components;
using Content.Shared.Lathe;
using Content.Shared.Research.Prototypes;
using Content.Server.Power.Components;
using Content.Shared.Disposal.Mailing;
using Content.Shared.Light.Components;
using Content.Shared.Light.EntitySystems;
using Content.Shared.Mobs.Components;
using Content.Shared.Power.Components;

using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;
using Ev = Content.Shared.DeadSpace.Gizmo.Script.GizmoEventKind;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Server.DeadSpace.Gizmo;

public sealed partial class GizmoRuntimeSystem
{

    [Dependency] private SharedMailingUnitSystem _mail = default!;
    [Dependency] private LatheSystem _lathes = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private RoundEndSystem _round = default!;
    [Dependency] private SharedPoweredLightSystem _fixtures = default!;
    [Dependency] private SharedDisposalUnitSystem _waste = default!;
    [Dependency] private SharedGasValveSystem _valves = default!;

    private static V ListValues(IEnumerable<string> values)
    {
        var list = values.Take(32).ToArray();
        if (list.Length == 0)
            return V.Zero;
        var array = new GizmoArray(list.Length, 0, 1);
        for (var i = 0; i < list.Length; i++)
            array.Cells[i] = new V(list[i]);
        return new V(array);
    }

    private V Race(Device judge, string action, V number)
    {
        var clock = judge.Comp;
        var now = _timing.CurTime;
        if (action == "winner")
            return new V(clock.Winner);
        if (action == "round" && number.AsNumber() is >= 5 and <= 3600 && Transform(judge).Anchored)
        {
            clock.BestLaps.Clear();
            clock.Winner = "";
            clock.RaceDeadline = now + TimeSpan.FromSeconds(number.AsNumber());
            return V.One;
        }
        if (action is "gate" or "post" or "finish" or "off" && number.AsNumber() is >= 0 and <= 32)
        {
            clock.RaceMode = action;
            clock.RaceNumber = (int) number.AsNumber();
            return V.One;
        }
        if (action == "top")
            return ListValues(clock.BestLaps.Where(k => !TerminatingOrDeleted(k.Key)).OrderBy(k => k.Value)
                .Take(10).Select(k => $"{Name(k.Key)} {k.Value:F2}"));
        if (!Transform(judge).Anchored || clock.Target is not { } target || !InReach(judge, target) ||
            !TryComp<GizmoRuntimeComponent>(target, out var runner) || Kind(target) != GizmoCaseKind.Robot ||
            !Ready(judge, "race", 0.3f))
            return V.Zero;
        if (action == "start")
        {
            runner.Judge = judge.Owner;
            runner.RaceStart = now;
            runner.Checkpoint = 0;
            return V.One;
        }
        if (runner.Judge is not { } first || !TryComp<GizmoRuntimeComponent>(first, out var start) ||
            start.Channel != clock.Channel || start.Operator != clock.Operator || start.Operator == null ||
            !Transform(first).Anchored || Transform(first).GridUid != Transform(judge).GridUid)
            return V.Zero;
        if (action == "check" && number.AsNumber() == runner.Checkpoint + 1 && runner.Checkpoint < 32)
            return new V(++runner.Checkpoint);
        if (action != "end" || runner.Checkpoint != number.AsNumber() || first != judge.Owner && clock.RaceMode != "finish")
            return V.Zero;
        var time = (now - runner.RaceStart).TotalSeconds;
        runner.Judge = null;
        runner.RaceStart = default;
        if (time > 0 && (start.BestLaps.Count < 32 || start.BestLaps.ContainsKey(target)))
            start.BestLaps[target] = Math.Min(start.BestLaps.GetValueOrDefault(target, double.MaxValue), time);
        Enqueue(target, Ev.Event, "finished", "value", new V(time));
        return new V(time);
    }

    internal string ProductionState(EntityUid machine, LatheComponent lathe, string? recipeId, bool blocked)
    {
        if (lathe.CurrentRecipe != null)
            return "running";
        if (blocked)
            return "blocked";
        if (lathe.Queue.Count > 0)
            return "waiting";
        if (string.IsNullOrEmpty(recipeId))
            return "idle";
        if (!_lathes.TryGetAvailableRecipes(machine, out var recipes, lathe) ||
            !recipes.Any(p => p.Id == recipeId) || !_proto.TryIndex<LatheRecipePrototype>(recipeId, out var recipe))
            return "unavailable";
        foreach (var (material, cost) in recipe.Materials)
        {
            var needed = SharedLatheSystem.AdjustMaterial(cost, recipe.ApplyMaterialDiscount, lathe.MaterialUseMultiplier);
            if (_materials.GetMaterialAmount(machine, material) < needed)
                return $"missing:{material}";
        }
        return "idle";
    }

    private V StationCall(Device dev, string command, V[] args)
    {
        if (Restricted(dev, "station") || !Module(dev, command == "machine" ? Role.Machine : Role.StationLink, out _) ||
            !Ready(dev, "station-read", 0.25f))
            return V.Zero;
        var r = dev.Comp;
        var key = args.ElementAtOrDefault(0).ToString();
        var value = args.ElementAtOrDefault(1);
        var text = value.ToString();
        var amount = (float) Math.Clamp(value.AsNumber(), 0, 100000);
        if (command == "station")
        {
            if (key == "shuttle")
                return new V(_round.ShuttleTimeLeft?.TotalSeconds ?? -1);
            if (key == "evac")
                return new V(r.LastShuttle = ShuttlePhase(r.LastShuttle));
            if (key == "cycleState")
                return new V(r.CycleState);
            if (key == "cancelCycle" && r.Cycle != null)
            {
                EndCycle(dev, "cancelled");
                return V.One;
            }
        }
        if (key == "unwatch")
        {
            r.WatchedMachine = null;
            r.SeenOrders = null;
            return V.One;
        }

        var target = r.Target ?? Machine(dev);
        if (target is not { } id || TerminatingOrDeleted(id) || _container.IsEntityInContainer(id) ||
            !InReach(dev, id) || TryComp<ApcPowerReceiverComponent>(id, out var power) && !power.Powered)
            return V.Zero;
        var card = Attached(dev, RobotCard);
        var trusted = card is { } inserted && _access.IsAllowed(inserted, id) &&
            TryComp<AccessComponent>(inserted, out var access) && access.Enabled ? access : null;
        bool Permit(string tag) => trusted != null && trusted.Tags.Contains(tag);
        if (HasComp<AccessReaderComponent>(id) && trusted == null)
            return V.Zero;
        if (key == "watch")
        {
            if (!Watchable(dev, id, card))
                return V.Zero;
            r.WatchedMachine = id;
            r.LastSignal = "";
            r.SeenOrders = null;
            r.NextMachine = TimeSpan.Zero;
            return V.One;
        }
        if (command == "station")
        {
            if (key == "fire" && HasComp<FireAlarmComponent>(id) && Permit("Engineering"))
                return new V(FireState(id));
            if (key == "room")
                return new V(RoomLabel(id));
            if (key == "seat" && !Restricted(dev, "people") && TryComp<StrapComponent>(id, out var seat))
            {
                var person = seat.BuckledEntities.FirstOrDefault();
                if (text == "count")
                    return new V(seat.BuckledEntities.Count);
                if (text == "who")
                    return person.IsValid() && InReach(dev, person) ? new V(person) : V.Zero;
                if (text == "buckle" || text == "unbuckle")
                {
                    if (Restricted(dev, "arm") || !Module(dev, Role.Arm, out _) || PilotedByMind(dev))
                        return V.Zero;
                    var patient = args.ElementAtOrDefault(2).Object ?? person;
                    if (!patient.IsValid() || TerminatingOrDeleted(patient) || !InReach(dev, patient) ||
                        !HasComp<BuckleComponent>(patient) || !_mobState.IsIncapacitated(patient) || !Ready(dev, "seat", 1))
                        return V.Zero;
                    return Flag(text == "buckle" ? _buckle.TryBuckle(patient, dev.Owner, id, popup: false) :
                        Enumerable.Contains(seat.BuckledEntities, patient) && _buckle.TryUnbuckle(patient, dev.Owner, popup: false));
                }
                return Flag(seat.BuckledEntities.Count != 0);
            }
            if (key == "orders" && HasComp<CargoOrderConsoleComponent>(id) && Permit("Cargo") &&
                TryComp<StationCargoOrderDatabaseComponent>(_station.GetOwningStation(id), out var db))
                return ListValues(db.AllOrders.Take(128).Skip(Math.Clamp((int) amount, 0, 128))
                    .Select(o => $"{o.OrderId} {o.ProductId} x{o.OrderQuantity} {OrderState(o)} {o.NumDispatched}"));
            if (key == "crew" && !Restricted(dev, "people") && Permit("Medical") &&
                TryComp<CrewMonitoringConsoleComponent>(id, out var console) && !console.AdminMonitor)
                return ListValues(console.ConnectedSensors.Values.Where(s => _timing.CurTime - s.Timestamp < TimeSpan.FromSeconds(console.SensorTimeout))
                    .Skip(Math.Clamp((int) amount, 0, 512))
                    .Select(s => $"{s.Name} / {s.Job} / {(s.IsAlive ? s.TotalDamage?.ToString() ?? "OK" : "DEAD")} / " +
                        (s.Coordinates is { } pos ? $"{pos.X:F1} {pos.Y:F1}" : "?")));
            if (key == "alarm" && HasComp<FireAlarmComponent>(id) && Permit("Engineering") && Ready(dev, "alarm", 20))
            {
                _interact.InteractHand(dev.Owner, id);
                return V.One;
            }
            if (key == "cycle" && TryComp<DoorComponent>(id, out var door) && RouteKey(dev, id, door) is { } user &&
                Ready(dev, "cycle", 1))
            {
                if (text is "in" or "out" && args.ElementAtOrDefault(2).Object is { } partner &&
                    args.ElementAtOrDefault(3).Object is { } vent && Permit("Atmospherics"))
                    return Flag(BeginCycle(dev, id, partner, vent, text == "out"));
                if (text == "close")
                    return Flag(_doors.TryClose(id, door, user));
                if (text != "open" || args.ElementAtOrDefault(2).Object is not { } other || other == id ||
                    !TryComp<DoorComponent>(other, out var pair) || !InReach(dev, other) || RouteKey(dev, other, pair) is not { } who)
                    return V.Zero;
                if (pair.State != DoorState.Closed)
                {
                    if (pair.State == DoorState.Open)
                        _doors.TryClose(other, pair, who);
                    return V.Zero;
                }
                return Flag(_doors.TryOpen(id, door, user, quiet: true));
            }
            return V.Zero;
        }

        if (command == "lightgroup")
        {
            if (key is not ("on" or "off" or "brightness" or "color") || !Permit("Engineering") ||
                !Ready(dev, "lightgroup", 2) || !SpendGlobal(ref _scansRemaining))
                return V.Zero;
            var count = 0;
            IEnumerable<EntityUid> lamps;
            if (TryComp<Content.Shared.DeviceLinking.DeviceLinkSourceComponent>(id, out var source))
            {
                var links = source.LinkedPorts;
                lamps = links.Keys.Take(32);
            }
            else if (HasComp<PoweredLightComponent>(id))
                lamps = _lookup.GetEntitiesInRange<PoweredLightComponent>(Transform(id).Coordinates, 4f).Select(lamp => lamp.Owner);
            else
                return V.Zero;
            foreach (var lamp in lamps.Take(16).ToArray())
            {
                if (!TryComp<PoweredLightComponent>(lamp, out var light) || Transform(lamp).GridUid != Transform(id).GridUid ||
                    !_access.IsAllowed(card!.Value, lamp))
                    continue;
                if (key is "on" or "off")
                    _fixtures.SetState(lamp, key == "on", light);
                else if (_fixtures.GetBulb(lamp, light) is { } bulb && TryComp<LightBulbComponent>(bulb, out var tube) &&
                         HasComp<PointLightComponent>(lamp))
                {
                    if (key == "brightness")
                    {
                        tube.LightEnergy = Math.Clamp(amount, 0.1f, 3f);
                        _light.SetEnergy(lamp, tube.LightEnergy);
                    }
                    else if (text.Length == 7 && text[0] == '#' && Color.TryFromHex(text, out var color))
                    {
                        tube.Color = color;
                        _light.SetColor(lamp, color);
                    }
                    else
                        continue;
                    Dirty(bulb, tube);
                }
                else
                    continue;
                count++;
            }
            return new V(count);
        }

        if (TryComp<Content.Server.Kitchen.Components.MicrowaveComponent>(id, out var oven))
        {
            var busy = HasComp<Content.Server.Kitchen.Components.ActiveMicrowaveComponent>(id);
            if (key == "busy")
                return Flag(busy);
            if (key == "count")
                return new V(oven.Storage.ContainedEntities.Count);
            if (key != "cook" || busy || amount < 1 || amount > oven.MaxCookTime || !float.IsFinite(amount) ||
                Restricted(dev, "weapons") || !Ready(dev, "cook", 3) ||
                !Content.Server.Kitchen.EntitySystems.MicrowaveSystem.HasContents(oven))
                return V.Zero;
            oven.CurrentCookTimerTime = (uint) amount;
            _microwave.Wzhzhzh(id, oven, dev.Owner);
            return Flag(HasComp<Content.Server.Kitchen.Components.ActiveMicrowaveComponent>(id));
        }
        if (TryComp<MaterialReclaimerComponent>(id, out var reclaimer) &&
            key is "reclaim" or "composition" or "reclaimstate")
            return Reclaim(dev, id, reclaimer, key);
        if (TryComp<LatheComponent>(id, out var printer))
        {
            if (key == "output")
                return MachineOutput(dev, id) is { } product ? new V(product) : V.Zero;
            if (key == "stock" && TryComp<MaterialStorageComponent>(id, out var stock))
                return new V(_materials.GetMaterialAmount(id, text, stock));
            if (key == "state")
                return new V(ProductionState(id, printer, args.Length > 1 ? text : null, MachineOutput(dev, id) != null));
            if (key is "pause" or "resume")
            {
                if (!Permit("Engineering") && !Permit("Cargo") || !Ready(dev, "production", 2))
                    return V.Zero;
                if (key == "resume")
                    return Flag(printer.CurrentRecipe == null && MachineOutput(dev, id) == null &&
                        _lathes.TryStartProducing(id, printer));
                if (printer.CurrentRecipe == null)
                    return V.Zero;
                _lathes.AbortProduction(id, printer);
                _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(dev):gizmo} paused {ToPrettyString(id):machine}");
                return V.One;
            }
            if (key == "batch")
            {
                if (printer.Queue.Count > 0 || printer.CurrentRecipe != null || MachineOutput(dev, id) != null)
                    return V.Zero;
                key = "print";
            }
            if (key == "materials" && TryComp<MaterialStorageComponent>(id, out var storage))
                return ListValues(storage.Storage.Skip(Math.Clamp((int) amount, 0, 1024)).Select(p => $"{p.Key} {p.Value}"));
            if (key == "jobs")
                return ListValues(printer.Queue.Select(batch => $"{batch.Recipe} {batch.ItemsRequested - batch.ItemsPrinted}")
                    .Prepend(printer.CurrentRecipe?.ToString() ?? "idle").Skip(Math.Clamp((int) amount, 0, 1024)));
            if (key == "queue")
                return new V(printer.Queue.Count + (printer.CurrentRecipe == null ? 0 : 1));
            if (key is not ("recipes" or "print") || !Ready(dev, "recipes", 1) ||
                !_lathes.TryGetAvailableRecipes(id, out var recipes, printer))
                return V.Zero;
            if (key == "recipes")
                return ListValues(recipes.Skip(Math.Clamp((int) amount, 0, 4096)).Select(p => p.ToString()));
            if (printer.Queue.Count >= 8 || !recipes.Any(p => p.ToString() == text) ||
                !_proto.TryIndex<LatheRecipePrototype>(text, out var recipe) || !Ready(dev, "print", 3) ||
                !_lathes.TryAddToQueue(id, recipe, 1, printer))
                return V.Zero;
            _lathes.TryStartProducing(id, printer);
            _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(dev):gizmo} queued {text} on {ToPrettyString(id):machine}");
            return V.One;
        }
        if (TryComp<DisposalUnitComponent>(id, out var disposal))
        {
            if (key == "pressure")
                return new V(Math.Clamp(_waste.GetPressure(id, disposal), 0, 1));
            if (key == "ready")
                return Flag(_waste.CanFlush(id, disposal));
            if (key == "count")
                return new V(disposal.Container.ContainedEntities.Count);
            if (key == "recipient")
                return new V(MailRecipient(disposal));
            if (key == "address" && TryComp<MailingUnitComponent>(id, out var destination))
                return new V(destination.Target ?? "");
            if (key == "forward")
            {
                text = MailRecipient(disposal);
                if (text == "" || !TryComp<MailingUnitComponent>(id, out var router) || !Enumerable.Contains(router.TargetList, text))
                    return V.Zero;
                key = "mail";
            }
            if (key == "destinations" && TryComp<MailingUnitComponent>(id, out var post))
                return ListValues(post.TargetList);
            if (key is not ("flush" or "mail") || !Ready(dev, "flush", 5) ||
                disposal.Container.ContainedEntities.Any(e => HasComp<MobStateComponent>(e)) ||
                !_waste.CanFlush(id, disposal))
                return V.Zero;
            if (key == "mail")
            {
                if (!_mail.SelectGizmoDestination(id, text))
                    return V.Zero;
            }
            return Flag(_waste.TryFlush(id, disposal));
        }
        if (!Permit("Atmospherics") || !Ready(dev, "atmos", 1))
            return V.Zero;
        if (key is "pipe" or "supply" or "tank" or "canister" or "fill")
            return GasControl(dev, id, args);
        if (!float.IsFinite(amount))
            return V.Zero;
        if (args.Length < 2)
        {
            if (TryComp<GasValveComponent>(id, out var valve))
                return Flag(valve.Open);
            if (TryComp<GasPressurePumpComponent>(id, out var pump))
                return key == "pressure" ? new V(pump.TargetPressure) : Flag(pump.Enabled);
            if (TryComp<GasMixerComponent>(id, out var mixer))
                return key switch
                {
                    "ratio" => new V(mixer.InletOneConcentration * 100),
                    "pressure" => new V(mixer.TargetPressure),
                    _ => Flag(mixer.Enabled),
                };
            if (TryComp<GasFilterComponent>(id, out var filter))
                return key == "gas" ? new V(filter.FilteredGas?.ToString() ?? "") : Flag(filter.Enabled);
            return V.Zero;
        }
        if (key == "open" && TryComp<GasValveComponent>(id, out var tap))
            _valves.Set(id, tap, amount != 0);
        else if (TryComp<GasPressurePumpComponent>(id, out var p) && key is "enabled" or "pressure")
        {
            if (key == "enabled")
                p.Enabled = amount != 0;
            else
                p.TargetPressure = Math.Min(amount, p.MaxTargetPressure);
            Dirty(id, p);
        }
        else if (TryComp<GasMixerComponent>(id, out var m) && key is "enabled" or "ratio" or "pressure")
        {
            if (key == "enabled")
                m.Enabled = amount != 0;
            else if (key == "pressure")
                m.TargetPressure = Math.Min(amount, m.MaxTargetPressure);
            else
            {
                m.InletOneConcentration = Math.Min(amount, 100) / 100;
                m.InletTwoConcentration = 1 - m.InletOneConcentration;
            }
            Dirty(id, m);
        }
        else if (TryComp<GasFilterComponent>(id, out var f))
        {
            if (key == "enabled")
                f.Enabled = amount != 0;
            else if (key == "gas" && Enum.TryParse<Gas>(text, true, out var gas) && Enum.IsDefined(gas))
                f.FilteredGas = gas;
            else if (key == "rate")
                f.TransferRate = Math.Min(amount, f.MaxTransferRate);
            else
                return V.Zero;
            Dirty(id, f);
        }
        else
            return V.Zero;
        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(dev):gizmo} set {key} to {text} on {ToPrettyString(id):machine} with {ToPrettyString(card):card}");
        return V.One;
    }
}
