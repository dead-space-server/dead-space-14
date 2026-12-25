// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Atmos.EntitySystems;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Stacks;
using Content.Shared.Tag;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Surgery;

[RegisterComponent]
public sealed partial class SurgeryDialysisFilterComponent : Component
{
    [DataField(required: true)] public FixedPoint2 Capacity;
    [DataField] public FixedPoint2 Processed;
    public float Remaining => Capacity > 0 ? Math.Clamp(1f - Processed.Float() / Capacity.Float(), 0f, 1f) : 0f;
}

public sealed partial class SurgerySupportSystem
{
    [Dependency] private ItemSlotsSystem _slots = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private BloodstreamSystem _blood = default!;
    [Dependency] private GasTankSystem _tanks = default!;
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private SharedStackSystem _stacks = default!;
    [Dependency] private TagSystem _tags = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;

    private const string Tank = "tank";
    private const string FilterSlot = "dialysisFilter";
    private const string OxygenatorSlot = "oxygenator";
    private const string GasSlot = "oxygenTank";
    private const float BypassGasPerSecond = 0.003f;
    private const float VentilatorGasPerSecond = 0.0015f;
    private const float SmallTankVolume = 0.66f;
    private static readonly ProtoId<TagPrototype> Bloodpack = "Bloodpack";
    private static readonly ProtoId<ReagentPrototype> DonorBlood = "DonorBlood";
    private static readonly ProtoId<ReagentPrototype> Dialysate = "SurgeryDialysate";
    private static readonly FixedPoint2 PrimeVolume = FixedPoint2.New(20);
    private static readonly FixedPoint2 DialysateDose = FixedPoint2.New(0.25f);

    private void InitializeSupplies()
    {
        SubscribeLocalEvent<SurgerySupportUnitComponent, ContainerIsInsertingAttemptEvent>(OnTankInsert);
        SubscribeLocalEvent<SurgerySupportUnitComponent, EntInsertedIntoContainerMessage>(OnInstalled);
        SubscribeLocalEvent<SurgerySupportUnitComponent, EntRemovedFromContainerMessage>(OnEjected);
        SubscribeLocalEvent<SurgerySupportUnitComponent, SolutionContainerChangedEvent>(OnFluidChanged);
        SubscribeLocalEvent<SurgerySupportUnitComponent, MapInitEvent>(OnUnitInit);
        SubscribeLocalEvent<SurgerySupportUnitComponent, InteractUsingEvent>(OnBloodpack);
        SubscribeLocalEvent<SurgeryDialysisFilterComponent, ExaminedEvent>(OnExamineFilter);
    }

    private void OnTankInsert(Entity<SurgerySupportUnitComponent> unit, ref ContainerIsInsertingAttemptEvent args)
    {
        if (unit.Comp.Portable && args.Container.ID == GasSlot
            && (!TryComp<GasTankComponent>(args.EntityUid, out var tank) || tank.Air.Volume > SmallTankVolume))
            args.Cancel();
    }

    private void OnInstalled(Entity<SurgerySupportUnitComponent> unit, ref EntInsertedIntoContainerMessage args)
    {
        RefreshDisplay(unit);
    }

    private void OnEjected(Entity<SurgerySupportUnitComponent> unit, ref EntRemovedFromContainerMessage args)
    {
        if (TerminatingOrDeleted(unit))
            return;

        if (unit.Comp.Patient is { } patient)
            Service(unit, patient, false);
        RefreshDisplay(unit);
    }

    private void OnFluidChanged(Entity<SurgerySupportUnitComponent> unit, ref SolutionContainerChangedEvent args)
    {
        RefreshDisplay(unit);
    }

    private void OnUnitInit(Entity<SurgerySupportUnitComponent> unit, ref MapInitEvent args)
    {
        RefreshDisplay(unit);
    }

    private EntityUid? Slot(EntityUid device, string name)
    {
        return _slots.TryGetSlot(device, name, out var slot) ? slot.Item : null;
    }

    private void OnBloodpack(Entity<SurgerySupportUnitComponent> unit, ref InteractUsingEvent args)
    {
        if (args.Handled || unit.Comp.Organ != LimbOrganMask.Heart || !_tags.HasTag(args.Used, Bloodpack)
            || !_solutions.TryGetSolution(unit.Owner, Tank, out var tank, out var reserve))
            return;

        args.Handled = true;
        if (reserve.AvailableVolume < PrimeVolume)
        {
            _popup.PopupEntity(Loc.GetString("ds-support-blood-full"), unit, args.User);
            return;
        }

        if (!_stacks.TryUse(args.Used, 1))
            return;

        _solutions.TryAddReagent(tank.Value, DonorBlood.Id, PrimeVolume);
        _popup.PopupEntity(Loc.GetString("ds-support-blood-filled", ("amount", PrimeVolume)), unit, args.User);
    }

    private bool PrepareSupplies(Entity<SurgerySupportUnitComponent> unit, EntityUid patient, EntityUid user)
    {
        if (unit.Comp.Organ == LimbOrganMask.Lungs)
            return CheckGas(unit, patient, user);

        if (!TryComp<BloodstreamComponent>(patient, out var blood))
            return false;

        if (unit.Comp.Organ == LimbOrganMask.Kidneys)
        {
            if (DialysisIssue(unit) is not { } issue)
                return true;

            _popup.PopupEntity(Loc.GetString(issue), unit, user);
            return false;
        }

        if (!_solutions.TryGetSolution(unit.Owner, Tank, out var tank, out var reserve))
            return false;

        var compatible = new List<ProtoId<ReagentPrototype>>();
        var available = FixedPoint2.Zero;
        foreach (var (id, amount) in reserve)
        {
            if (id.Prototype != DonorBlood.Id && !IsBlood(blood, id.Prototype))
                continue;

            compatible.Add(id.Prototype);
            available += amount;
        }

        if (available < PrimeVolume)
        {
            _popup.PopupEntity(Loc.GetString("ds-support-prime", ("amount", PrimeVolume)), unit, user);
            return false;
        }

        reserve.SplitSolutionWithOnly(PrimeVolume, compatible.ToArray());
        _solutions.UpdateChemicals(tank.Value, false);
        return true;
    }

    private static bool IsBlood(BloodstreamComponent blood, string prototype)
    {
        foreach (var (id, _) in blood.BloodReferenceSolution.Contents)
        {
            if (id.Prototype == prototype)
                return true;
        }

        return false;
    }

    private Gas BreathingGas(EntityUid patient)
    {
        return TryComp<HumanoidAppearanceComponent>(patient, out var look)
               && _prototypes.TryIndex<SurgerySpeciesPrototype>(look.Species.Id, out var profile)
            ? profile.BreathingGas
            : Gas.Oxygen;
    }

    private static float GasRate(SurgerySupportUnitComponent unit)
    {
        return unit.Organ == LimbOrganMask.Heart ? BypassGasPerSecond : VentilatorGasPerSecond;
    }

    private bool TryGas(Entity<SurgerySupportUnitComponent> unit, EntityUid? patient,
        out Entity<GasTankComponent> source, out Gas gas)
    {
        source = default;
        gas = Gas.Oxygen;
        if (Slot(unit, GasSlot) is not { } uid || !TryComp<GasTankComponent>(uid, out var tank))
            return false;

        var air = tank.Air;
        if (air.TotalMoles < GasRate(unit.Comp) || unit.Comp.Portable && air.Volume > SmallTankVolume)
            return false;

        gas = air.GetMoles(Gas.Nitrogen) > air.GetMoles(Gas.Oxygen) ? Gas.Nitrogen : Gas.Oxygen;
        if (air.GetMoles(gas) < air.TotalMoles * 0.95f || gas == Gas.Nitrogen && air.GetMoles(Gas.Oxygen) > 0)
            return false;

        source = (uid, tank);
        return patient == null || BreathingGas(patient.Value) == gas;
    }

    private bool CheckGas(Entity<SurgerySupportUnitComponent> unit, EntityUid patient, EntityUid user)
    {
        if (TryGas(unit, patient, out _, out _))
            return true;

        _popup.PopupEntity(Loc.GetString(GasNeeded(patient)), unit, user);
        return false;
    }

    private string GasNeeded(EntityUid patient)
    {
        return BreathingGas(patient) == Gas.Nitrogen ? "ds-support-nitrogen-needed" : "ds-support-gas-needed";
    }

    private void SupplyGas(Entity<SurgerySupportUnitComponent> unit, Entity<GasTankComponent> source, EntityUid patient)
    {
        var rate = GasRate(unit.Comp);
        var amount = source.Comp.Air.TotalMoles;
        if (_tanks.RemoveAir(source, rate) is not { } breath)
            return;
        if (amount >= 30 * rate && source.Comp.Air.TotalMoles < 30 * rate)
            _popup.PopupEntity(Loc.GetString("ds-support-gas-low"), unit);
        Ventilate(patient, breath, unit.Comp.Organ == LimbOrganMask.Heart);
    }

    private void RunVentilator(Entity<SurgerySupportUnitComponent> unit, EntityUid patient, bool tick)
    {
        if (!TryGas(unit, patient, out var source, out _))
        {
            _popup.PopupEntity(Loc.GetString(GasNeeded(patient)), unit);
            Disconnect(unit);
            return;
        }

        if (!tick)
            return;

        if (unit.Comp.Portable && !_cells.TryUseCharge(unit.Owner, unit.Comp.CellPerSecond))
        {
            Disconnect(unit);
            return;
        }

        SupplyGas(unit, source, patient);
        if (source.Comp.Air.TotalMoles < VentilatorGasPerSecond || !Powered(unit))
        {
            _popup.PopupEntity(Loc.GetString(!Powered(unit) ? "ds-support-no-cell" : "ds-support-vent-tank"), unit);
            Disconnect(unit);
        }
    }

    private void UpdateOxygenator(Entity<SurgerySupportUnitComponent> unit, EntityUid patient,
        SurgerySupportComponent support, bool tick)
    {
        var fitted = Slot(unit, OxygenatorSlot) != null;
        var ready = TryGas(unit, patient, out var source, out _) && fitted;
        if (support.Oxygenated != ready)
        {
            support.Oxygenated = ready;
            _popup.PopupEntity(Loc.GetString(ready ? "ds-support-oxygen-on" : "ds-support-oxygen-off"), unit);
            if (!ready)
                _limbs.RecheckLife(patient);
        }
        else if (!tick && fitted && !ready && !unit.Comp.OxygenWarning)
        {
            _popup.PopupEntity(Loc.GetString(GasNeeded(patient)), unit);
        }

        unit.Comp.OxygenWarning = fitted && !ready;
        if (!tick || !ready || (support.Connected & LimbOrganMask.Lungs) != 0)
            return;

        SupplyGas(unit, source, patient);
    }

    private string? DialysisIssue(EntityUid device)
    {
        if (!TryComp<SurgeryDialysisFilterComponent>(Slot(device, FilterSlot), out var filter))
            return "ds-support-no-filter";
        if (filter.Processed >= filter.Capacity)
            return "ds-support-filter-spent";
        if (!_solutions.TryGetSolution(device, Tank, out _, out var solution) || solution.Volume < DialysateDose)
            return "ds-support-empty";
        if (solution.GetTotalPrototypeQuantity(Dialysate.Id) != solution.Volume)
            return "ds-support-mix";
        return null;
    }

    private void Dialyze(Entity<SurgerySupportUnitComponent> unit, EntityUid patient, bool tick)
    {
        if (DialysisIssue(unit) is { } issue)
        {
            _popup.PopupEntity(Loc.GetString(issue), unit);
            Disconnect(unit);
            return;
        }

        if (!tick)
            return;

        if (!TryComp<BloodstreamComponent>(patient, out var blood)
            || !_solutions.TryGetSolution(patient, blood.BloodSolutionName, out var bloodEntity, out var solution)
            || !_solutions.TryGetSolution(unit.Owner, Tank, out var tank, out var supply)
            || !TryComp<SurgeryDialysisFilterComponent>(Slot(unit, FilterSlot), out var filter))
        {
            Disconnect(unit);
            return;
        }

        var flow = FixedPoint2.Min(filter.Capacity - filter.Processed,
            FixedPoint2.New(2f * Math.Clamp(_blood.GetBloodLevel((patient, blood)), 0f, 1f)));
        if (flow <= 0)
        {
            _popup.PopupEntity(Loc.GetString("ds-support-no-flow"), unit);
            Disconnect(unit);
            return;
        }

        var before = supply.Volume;
        _solutions.SplitSolution(tank.Value, DialysateDose);
        var remaining = filter.Remaining;
        var efficiency = flow.Float() * 0.5f * (0.5f + remaining * 0.5f);
        filter.Processed += flow;

        List<ProtoId<ReagentPrototype>>? soluble = null;
        foreach (var (id, _) in solution)
        {
            if (IsBlood(blood, id.Prototype)
                || id.Prototype.StartsWith("GraftCells", StringComparison.Ordinal)
                || Array.IndexOf(_atmosphere.GasReagents, id.Prototype) >= 0
                || _prototypes.Index<ReagentPrototype>(id.Prototype).Group == "Biological")
                continue;

            (soluble ??= []).Add(id.Prototype);
        }

        if (soluble != null)
        {
            solution.SplitSolutionWithOnly(FixedPoint2.New(efficiency), soluble.ToArray());
            _solutions.UpdateChemicals(bloodEntity.Value, false);
        }

        Heal(patient, "Poison", 0.25f * efficiency);
        if (remaining > 0.2f && filter.Remaining <= 0.2f)
            _popup.PopupEntity(Loc.GetString("ds-support-filter-low"), unit);
        if (before >= 5 && supply.Volume < 5)
            _popup.PopupEntity(Loc.GetString("ds-support-fluid-low"), unit);
        if (filter.Processed >= filter.Capacity || supply.Volume < DialysateDose)
        {
            _popup.PopupEntity(Loc.GetString(filter.Processed >= filter.Capacity
                ? "ds-support-filter-spent" : "ds-support-empty"), unit);
            Disconnect(unit);
        }
    }

    private void OnExamineFilter(Entity<SurgeryDialysisFilterComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(FilterStatus(ent.Comp));
    }

    private string FilterStatus(SurgeryDialysisFilterComponent filter)
    {
        return Loc.GetString("ds-support-filter-status", ("percent", (int) MathF.Ceiling(100f * filter.Remaining)),
            ("volume", filter.Processed));
    }

    private void ExamineSupplies(Entity<SurgerySupportUnitComponent> unit, ref ExaminedEvent args)
    {
        if (!Powered(unit))
            args.PushMarkup(Loc.GetString(unit.Comp.Portable ? "ds-support-no-cell" : "ds-support-no-power"));
        if (unit.Comp.Organ != LimbOrganMask.Lungs)
            args.PushMarkup(Loc.GetString(unit.Comp.Organ == LimbOrganMask.Heart
                ? "ds-support-blood-reserve" : "ds-support-dialysate-reserve", ("amount", Reserve(unit))));

        if (unit.Comp.Organ == LimbOrganMask.Kidneys)
        {
            if (TryComp<SurgeryDialysisFilterComponent>(Slot(unit, FilterSlot), out var filter))
                args.PushMarkup(FilterStatus(filter));
            if (DialysisIssue(unit) is { } issue)
                args.PushMarkup(Loc.GetString(issue));
            return;
        }

        if (unit.Comp.Portable)
        {
            var secondsLeft = _cells.GetRemainingUses(unit.Owner, unit.Comp.CellPerSecond);
            args.PushMarkup(Loc.GetString("ds-support-cell-stock", ("seconds", secondsLeft)));
        }

        if (unit.Comp.Organ == LimbOrganMask.Heart)
        {
            args.PushMarkup(Loc.GetString("ds-support-blood-use", ("amount", PrimeVolume)));
            if (Slot(unit, OxygenatorSlot) == null)
                args.PushMarkup(Loc.GetString("ds-support-pump-only"));
            else if (unit.Comp.Patient is { } patient && Already(patient, LimbOrganMask.Lungs))
                args.PushMarkup(Loc.GetString("ds-support-standby"));
        }

        if (!TryGas(unit, unit.Comp.Patient, out var source, out var gas))
        {
            args.PushMarkup(Loc.GetString(unit.Comp.Patient is { } target ? GasNeeded(target) : "ds-support-vent-tank"));
            return;
        }

        var seconds = (int) (source.Comp.Air.TotalMoles / GasRate(unit.Comp));
        args.PushMarkup(Loc.GetString(gas == Gas.Oxygen ? "ds-support-gas-stock" : "ds-support-nitrogen-stock",
            ("seconds", seconds)));
    }
}
