// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.Nodes;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.Piping.Trinary.Components;
using Content.Shared.Atmos.Piping.Unary.Components;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.Materials;
using Content.Shared.Mobs.Components;
using Content.Shared.Stacks;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;
using Role = Content.Shared.DeadSpace.Gizmo.GizmoPartRole;
using V = Content.Shared.DeadSpace.Gizmo.Script.GizmoValue;

namespace Content.Server.DeadSpace.Gizmo;

[RegisterComponent]
public sealed partial class GizmoFlowMeterComponent : Component
{
    internal readonly Dictionary<string, double> Total = new();

    internal void Record(string input, string output, float moles)
    {
        Total[input] = Total.GetValueOrDefault(input) - moles;
        Total[output] = Total.GetValueOrDefault(output) + moles;
    }
}

public sealed partial class GizmoRuntimeSystem
{
    [Dependency] private NodeContainerSystem _pipes = default!;
    [Dependency] private SharedMaterialReclaimerSystem _reclaimer = default!;

    private V Reclaim(Device dev, EntityUid machine, MaterialReclaimerComponent reclaimer, string key)
    {
        if (HasComp<ActiveMaterialReclaimerComponent>(machine))
            return new V("busy");
        if (!_reclaimer.CanStart(machine, reclaimer))
            return new V("offline");
        if (Restricted(dev, "arm") || !Module(dev, Role.Arm, out _) ||
            Comp<GizmoCaseComponent>(dev).Locked ||
            Cargo(dev) is not { } item || !Loose(item) || HasComp<MobStateComponent>(item) ||
            !TryComp<PhysicalCompositionComponent>(item, out var parts) || parts.MaterialComposition.Count == 0)
            return new V("unsuitable");

        var count = TryComp<StackComponent>(item, out var stack) ? stack.Count : 1;
        if (key == "composition")
            return ListValues(parts.MaterialComposition.Select(p => $"{p.Key} {(long) p.Value * count}"));
        if (MachineOutput(dev, machine) != null ||
            TryComp<MaterialStorageComponent>(machine, out var storage) && storage.StorageLimit is { } limit &&
            storage.Storage.Values.Sum(v => (long) v) + parts.MaterialComposition.Values.Sum(v => (long) v * count) > limit)
            return new V("blocked");
        if (key == "reclaimstate")
            return new V("ready");
        if (!Ready(dev, "reclaim", 1) || !_reclaimer.TryStartProcessItem(machine, item, reclaimer, dev.Owner))
            return new V("rejected");
        return new V("started");
    }

    private GasMixture? PipeGas(EntityUid id, string name) =>
        _pipes.TryGetNode(id, name, out PipeNode? node) && node.NodeGroup?.Nodes.Count > 1 ? node.Air : null;

    internal V GasControl(Device dev, EntityUid id, V[] args)
    {
        var key = args.ElementAtOrDefault(0).ToString();
        var option = args.ElementAtOrDefault(1).ToString();
        var parameter = args.ElementAtOrDefault(2);
        if (key == "supply" && TryComp<GasMixerComponent>(id, out var mixer))
        {
            if (!mixer.Enabled)
                return new V("off");
            var first = PipeGas(id, mixer.InletOne);
            var second = PipeGas(id, mixer.InletTwo);
            var output = PipeGas(id, mixer.Outlet);
            if (output == null)
                return new V("disconnected");
            if (mixer.InletOneConcentration > 0 && !(first?.TotalMoles > 0))
                return new V("inletOne");
            if (mixer.InletTwoConcentration > 0 && !(second?.TotalMoles > 0))
                return new V("inletTwo");
            return new V(output.Pressure >= mixer.TargetPressure ? "full" : "ready");
        }
        if (key == "pipe")
        {
            var gas = PipeGas(id, option);
            if (gas == null)
            {
                dev.Comp.PipeReadings.Remove(option);
                return new V("disconnected");
            }
            if (parameter.ToString() != "flow")
                return GasValue(gas, parameter.ToString());
            var now = _timing.CurTime;
            var meter = HasComp<GasMixerComponent>(id) || HasComp<GasPressurePumpComponent>(id)
                ? EnsureComp<GizmoFlowMeterComponent>(id) : null;
            var total = meter?.Total.GetValueOrDefault(option) ?? gas.TotalMoles;
            var readings = dev.Comp.PipeReadings;
            if (readings.Count >= 8 && !readings.ContainsKey(option))
                readings.Clear();
            var sampled = readings.TryGetValue(option, out var sample);
            readings[option] = (id, now, total);
            if (!sampled || sample.Device != id || now <= sample.At)
                return new V("sampling");
            return new V((total - sample.Moles) / (now - sample.At).TotalSeconds);
        }
        if (!TryComp<GasCanisterComponent>(id, out var canister))
            return V.Zero;
        if (key == "canister")
            return GasValue(canister.Air, option);
        if (canister.GasTankSlot.Item is not { } tank || !TryComp<GasTankComponent>(tank, out var bottle))
            return key == "fill" ? new V("removed") : V.Zero;
        if (key == "tank")
            return args.Length == 1 ? new V(tank) : GasValue(bottle.Air, option);
        if (key != "fill" || parameter.Object != tank || canister.ReleaseValve ||
            args[1].AsNumber() is not (> 0 and <= 100000))
            return new V("refused");
        var target = Math.Clamp((float) args[1].AsNumber(), canister.MinReleasePressure, canister.MaxReleasePressure);
        if (bottle.Air.Pressure >= target - 0.1f)
            return new V("full");
        if (!_atmos.ReleaseGasTo(canister.Air, bottle.Air, target))
            return new V("empty");
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(dev):gizmo} filled {ToPrettyString(tank):tank} from {ToPrettyString(id):canister} to {target} kPa");
        return new V(bottle.Air.Pressure >= target - 0.1f ? "full" : "filling");
    }

    private static V GasValue(GasMixture gas, string field) => field switch
    {
        "pressure" => new V(gas.Pressure),
        "temperature" => new V(gas.Temperature),
        "moles" => new V(gas.TotalMoles),
        "state" => new V(gas.TotalMoles > 0 ? "connected" : "empty"),
        _ => Enum.TryParse<Gas>(field, true, out var kind) && Enum.IsDefined(kind) ? Share(gas, kind) : V.Zero,
    };
}
