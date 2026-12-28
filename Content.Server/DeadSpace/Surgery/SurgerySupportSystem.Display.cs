// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Body.Components;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.FixedPoint;
using Content.Shared.Power.EntitySystems;

namespace Content.Server.DeadSpace.Surgery;

public sealed partial class SurgerySupportSystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedBatterySystem _battery = default!;

    private static int Gauge(float fraction) => Math.Clamp((int) MathF.Ceiling(fraction * 5), 0, 5);

    private int GasLevel(Entity<SurgerySupportUnitComponent> unit)
    {
        if (!TryGas(unit, unit.Comp.Patient, out var tank, out _))
            return 0;

        return Gauge(tank.Comp.Air.TotalMoles / (tank.Comp.Air.Volume * 0.41027581f));
    }

    private FixedPoint2 Reserve(Entity<SurgerySupportUnitComponent> unit)
    {
        if (!_solutions.TryGetSolution(unit.Owner, Tank, out _, out var solution))
            return FixedPoint2.Zero;

        if (unit.Comp.Organ == LimbOrganMask.Kidneys)
            return solution.GetTotalPrototypeQuantity(Dialysate.Id);

        var blood = CompOrNull<BloodstreamComponent>(unit.Comp.Patient);
        var amount = FixedPoint2.Zero;
        foreach (var (id, volume) in solution)
        {
            if (id.Prototype == DonorBlood.Id || (blood != null
                    ? IsBlood(blood, id.Prototype)
                    : id.Prototype is "Sap" or "Slime" or "Sugar" ||
                      id.Prototype.EndsWith("Blood", StringComparison.Ordinal) &&
                      _prototypes.Index<Content.Shared.Chemistry.Reagent.ReagentPrototype>(id.Prototype).Group == "Biological"))
                amount += volume;
        }

        return amount;
    }

    private void RefreshDisplay(Entity<SurgerySupportUnitComponent> unit)
    {
        if (!unit.Comp.Initialized || TerminatingOrDeleted(unit))
            return;

        var powered = Powered(unit);
        var display = !powered ? "Off" : unit.Comp.Patient == null ? "Idle" : "Running";
        var organ = unit.Comp.Organ;
        var reserve = organ == LimbOrganMask.Lungs ? GasLevel(unit) : Gauge(Reserve(unit).Float() / 100f);
        var secondary = 0;
        if (organ == LimbOrganMask.Kidneys && TryComp<SurgeryDialysisFilterComponent>(Slot(unit, FilterSlot), out var filter))
            secondary = Gauge(filter.Remaining);
        else if (organ == LimbOrganMask.Heart && Slot(unit, OxygenatorSlot) != null)
            secondary = GasLevel(unit);
        else if (unit.Comp.Portable && _cells.TryGetBatteryFromSlot(unit.Owner, out var cell))
            secondary = Gauge(_battery.GetChargeLevel(cell.Value.AsNullable()));

        _appearance.SetData(unit.Owner, SurgerySupportVisuals.Display, display);
        _appearance.SetData(unit.Owner, SurgerySupportVisuals.Reserve, powered ? reserve : 0);
        if (organ != LimbOrganMask.Lungs || unit.Comp.Portable)
            _appearance.SetData(unit.Owner, SurgerySupportVisuals.Secondary, powered ? secondary : 0);
    }
}
