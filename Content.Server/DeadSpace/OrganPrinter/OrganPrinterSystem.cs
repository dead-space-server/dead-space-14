// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DeadSpace.Surgery;
using Content.Server.DeadSpace.Genetics;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Interaction;
using Content.Server.Materials;
using Content.Server.Popups;
using Content.Server.Power.EntitySystems;
using Content.Shared.DeadSpace.OrganPrinter;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeviceLinking;
using Content.Shared.Materials;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.OrganPrinter;

public sealed partial class OrganPrinterSystem : EntitySystem
{
    private const int MaxProductIdLength = 64;

    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;

    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SurgeryGraftSystem _graft = default!;
    [Dependency] private SurgeryOrganFreshSystem _fresh = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private MaterialStorageSystem _material = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private TransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GeneticsIncubatorLinkComponent, InteractUsingEvent>(OnCatalyst);
        SubscribeLocalEvent<OrganPrinterComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<OrganPrinterComponent, BeforeActivatableUIOpenEvent>(OnBeforeUiOpen);
        SubscribeLocalEvent<OrganPrinterComponent, MaterialAmountChangedEvent>(OnMaterialAmountChanged);
        SubscribeLocalEvent<OrganPrinterComponent, OrganPrinterPrintMessage>(OnPrint);
        SubscribeLocalEvent<OrganPrinterComponent, OrganPrinterEjectMessage>(OnEject);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<OrganPrinterComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.PrintingProduct == null)
                continue;

            if (!this.IsPowered(uid, EntityManager))
            {
                comp.PrintEndTime += TimeSpan.FromSeconds(frameTime);
                continue;
            }

            if (_timing.CurTime < comp.PrintEndTime)
                continue;

            FinishPrint((uid, comp));
        }
    }

    private void OnMapInit(Entity<OrganPrinterComponent> ent, ref MapInitEvent args)
    {
        _appearance.SetData(ent.Owner, OrganPrinterVisuals.Working, false);
    }

    private void OnBeforeUiOpen(Entity<OrganPrinterComponent> ent, ref BeforeActivatableUIOpenEvent args)
    {
        UpdateUi(ent);
    }

    private void OnMaterialAmountChanged(Entity<OrganPrinterComponent> ent, ref MaterialAmountChangedEvent args)
    {
        UpdateUi(ent);
    }

    private void OnPrint(Entity<OrganPrinterComponent> ent, ref OrganPrinterPrintMessage args)
    {
        if (!args.Actor.Valid || !_ui.HasUi(ent.Owner, OrganPrinterUiKey.Key) ||
            args.Product.Id is not { Length: > 0 and <= MaxProductIdLength })
            return;

        if (!this.IsPowered(ent.Owner, EntityManager))
        {
            _popup.PopupEntity(Loc.GetString("organ-printer-no-power"), ent.Owner, args.Actor);
            return;
        }

        if (ent.Comp.PrintingProduct != null)
        {
            _popup.PopupEntity(Loc.GetString("organ-printer-busy"), ent.Owner, args.Actor);
            return;
        }

        var entry = FindEntry(ent.Comp, args.Group, args.Product.Id);
        if (entry == null)
            return;
        if (!_material.TryChangeMaterialAmount(ent.Owner, ent.Comp.Material, -entry.Cost))
        {
            _popup.PopupEntity(Loc.GetString("organ-printer-no-biomass", ("need", entry.Cost)), ent.Owner, args.Actor);
            return;
        }

        ent.Comp.PrintGroup = entry.Group;
        Start(ent, entry.Product, ent.Comp.PrintDuration);
        _popup.PopupEntity(Loc.GetString("organ-printer-started"), ent.Owner, args.Actor);
        UpdateUi(ent);
    }

    private OrganPrinterEntry? FindEntry(OrganPrinterComponent machine, OrganSpeciesGroup group, string product)
    {
        var entry = machine.Entries.Find(candidate => candidate.Group == group && candidate.Product.Id == product);
        return entry is { Cost: > 0 } && _proto.HasIndex(entry.Product) ? entry : null;
    }

    private void OnEject(Entity<OrganPrinterComponent> ent, ref OrganPrinterEjectMessage args)
    {
        if (!args.Actor.Valid || !_ui.HasUi(ent.Owner, OrganPrinterUiKey.Key))
            return;

        if (!this.IsPowered(ent.Owner, EntityManager))
            _popup.PopupEntity(Loc.GetString("organ-printer-no-power"), ent.Owner, args.Actor);
        else if (ent.Comp.PrintingProduct != null)
            _popup.PopupEntity(Loc.GetString("organ-printer-busy"), ent.Owner, args.Actor);
        else if (!TryEject(ent))
            _popup.PopupEntity(Loc.GetString("organ-printer-eject-empty"), ent.Owner, args.Actor);
        else
            UpdateUi(ent);
    }

    private void OnCatalyst(Entity<GeneticsIncubatorLinkComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || HasComp<GeneticCatalystComponent>(ent) ||
            !_solutions.TryGetDrainableSolution(args.Used, out var solution, out var contents) ||
            contents.GetTotalPrototypeQuantity("GeneticCultureCatalyst") < 5)
            return;

        if (_solutions.RemoveReagent(solution.Value, "GeneticCultureCatalyst", 5) != 5)
            return;
        args.Handled = true;
        AddComp<GeneticCatalystComponent>(ent);
        _popup.PopupEntity(Loc.GetString("genetics-incubator-catalyst"), ent.Owner, args.User);
    }

    private void Start(Entity<OrganPrinterComponent> ent, EntProtoId product, TimeSpan duration)
    {
        if (RemComp<GeneticCatalystComponent>(ent))
            duration *= OrganPrinterComponent.CatalystMultiplier;
        ent.Comp.PrintingProduct = product;
        ent.Comp.CycleDuration = duration;
        ent.Comp.PrintEndTime = _timing.CurTime + duration;
        _appearance.SetData(ent.Owner, OrganPrinterVisuals.Working, true);
    }

    internal GeneticsIncubatorInfo? ReadLinked(Entity<GeneticsWorkbenchComponent> lab)
    {
        if (lab.Comp.Incubator is not { } target || TerminatingOrDeleted(target) ||
            !TryComp<GeneticsIncubatorLinkComponent>(target, out var link) || link.Console != lab.Owner ||
            !TryComp<OrganPrinterComponent>(target, out var machine))
            return null;

        var powered = this.IsPowered(target, EntityManager);
        var online = Transform(target).Anchored && powered &&
            TryComp<DeviceLinkSourceComponent>(lab.Owner, out var source) &&
            _transform.GetMapCoordinates(lab.Owner).InRange(_transform.GetMapCoordinates(target), source.Range);
        var busy = machine.PrintingProduct != null;
        var remaining = busy ? machine.PrintEndTime - _timing.CurTime : TimeSpan.Zero;
        var seconds = Math.Max(0, (int) Math.Ceiling(remaining.TotalSeconds));
        return new GeneticsIncubatorInfo(_material.GetMaterialAmount(target, machine.Material), online, busy, seconds,
            MetaData(target).EntityPrototype?.ID, machine.PrintingProduct?.Id, HasComp<GeneticCatalystComponent>(target),
            busy ? machine.CycleDuration : default, busy && powered ? machine.PrintEndTime : default,
            busy && !powered ? remaining : null);
    }

    internal string? Reserve(EntityUid lab, int cost, TissueOrder? order)
    {
        if (TryComp<GeneticsWorkbenchComponent>(lab, out var console) && console.Incubator is { } paired)
        {
            if (CheckMachine((lab, console), out _) is { } issue)
                return issue;
            return StartOrder(paired, cost, order);
        }

        if (order?.Voice != null || order?.Recovery != null)
            return "genetics-incubator-unlinked";

        EntityUid? selected = null;
        var best = float.MaxValue;
        var nearby = false;
        var origin = Transform(lab).Coordinates;
        var query = EntityQueryEnumerator<OrganPrinterComponent, GeneticsIncubatorLinkComponent>();
        while (query.MoveNext(out var uid, out var machine, out var link))
        {
            if (link.Console != null ||
                machine.PrintingProduct != null || !Transform(uid).Anchored || !this.IsPowered(uid, EntityManager) ||
                !origin.TryDistance(EntityManager, Transform(uid).Coordinates, out var distance) || distance > 5 || distance >= best)
                continue;

            nearby = true;
            if (_material.GetMaterialAmount(uid, machine.Material) < cost)
                continue;
            selected = uid;
            best = distance;
        }

        if (selected is not { } target)
            return nearby ? "genetics-incubator-short" : "genetics-incubator-missing";

        return StartOrder(target, cost, order);
    }

    private string? StartOrder(EntityUid target, int cost, TissueOrder? order)
    {
        var comp = Comp<OrganPrinterComponent>(target);
        if (!_material.TryChangeMaterialAmount(target, comp.Material, -cost))
            return "genetics-incubator-short";

        if (order != null)
        {
            EnsureComp<GeneticOrderComponent>(target).Order = order;
            if (order.Voice is { } proxy)
                Comp<Content.Server.DeadSpace.Changeling.AbsorbedVoiceComponent>(proxy).Printer = target;
            Start((target, comp), order.Product, TimeSpan.FromSeconds(order.Shell != null ? 180 : order.Child != null ? 60 : GeneticsIncubatorInfo.BrainSeconds));
        }

        return null;
    }

    internal void CancelVoiceBrain(EntityUid printer, EntityUid proxy)
    {
        if (TerminatingOrDeleted(printer) || !TryComp<OrganPrinterComponent>(printer, out var machine) ||
            !TryComp<GeneticOrderComponent>(printer, out var job) || job.Order?.Voice != proxy)
            return;

        job.Order = null;
        machine.PrintingProduct = null;
        _appearance.SetData(printer, OrganPrinterVisuals.Working, false);
    }

    private string? CheckMachine(Entity<GeneticsWorkbenchComponent> lab, out Entity<OrganPrinterComponent> machine)
    {
        machine = default;
        if (lab.Comp.Incubator is not { } target || ReadLinked(lab) is not { } info)
            return "genetics-incubator-unlinked";
        if (!info.Online)
            return "genetics-incubator-offline";
        if (info.Busy)
            return "genetics-incubator-busy";
        machine = (target, Comp<OrganPrinterComponent>(target));
        return null;
    }

    internal string GrowTissue(Entity<GeneticsWorkbenchComponent> lab, GeneticsTissue tissue)
    {
        if (CheckMachine(lab, out var printer) is { } issue)
            return issue;

        var machine = printer.Comp;
        var entry = FindEntry(machine, tissue.Group, tissue.Product);
        if (entry == null)
            return "genetics-culture-invalid";
        if (!_material.TryChangeMaterialAmount(printer.Owner, machine.Material, -entry.Cost))
            return "genetics-incubator-short";

        machine.PrintGroup = entry.Group;
        Start(printer, entry.Product, machine.Duration(entry.Product));
        return "genetics-incubator-started";
    }

    internal string EjectBiomass(Entity<GeneticsWorkbenchComponent> lab)
    {
        if (CheckMachine(lab, out var printer) is { } issue)
            return issue;

        return TryEject(printer) ? "genetics-biomass-ejected" : "organ-printer-eject-empty";
    }

    private bool TryEject(Entity<OrganPrinterComponent> printer)
    {
        var material = printer.Comp.Material;
        var amount = _material.GetMaterialAmount(printer.Owner, material);
        if (amount <= 0 || !_material.TryChangeMaterialAmount(printer.Owner, material, -amount))
            return false;

        _material.SpawnMultipleFromMaterial(amount, material, _transform.GetMoverCoordinates(printer.Owner));
        return true;
    }

    private void FinishPrint(Entity<OrganPrinterComponent> ent)
    {
        if (ent.Comp.PrintingProduct is not { } product)
            return;

        ent.Comp.PrintingProduct = null;
        _appearance.SetData(ent.Owner, OrganPrinterVisuals.Working, false);

        var printed = Spawn(product, _transform.GetMapCoordinates(ent.Owner), null, _transform.GetWorldRotation(ent.Owner));
        var shell = false;
        if (TryComp<GeneticOrderComponent>(ent, out var job) && job.Order is { } order)
        {
            shell = order.Shell != null;
            job.Order = null;
            EntityManager.System<GeneticsSystem>().FinishTissue(printed, order);
        }
        else if (ent.Comp.GroupSpecies.TryGetValue(ent.Comp.PrintGroup, out var species))
            _graft.MarkPrinted(printed, species);
        if (!shell)
            _fresh.MakeFresh(printed);

        var incubator = HasComp<GeneticsIncubatorLinkComponent>(ent);
        if (incubator)
            EntityManager.System<GeneticsSystem>().RefreshIncubator(ent.Owner);
        else
            UpdateUi(ent);
        _audio.PlayPvs(ent.Comp.PrintSound, ent.Owner);
        var message = incubator ? "genetics-incubator-printed" : "organ-printer-printed";
        _popup.PopupEntity(Loc.GetString(message, ("name", Name(printed))), ent.Owner);
    }

    public void UpdateUi(Entity<OrganPrinterComponent> ent)
    {
        if (!_ui.HasUi(ent.Owner, OrganPrinterUiKey.Key))
            return;

        _ui.SetUiState(ent.Owner, OrganPrinterUiKey.Key, BuildState(ent.Owner, ent.Comp));
    }

    private OrganPrinterUpdateState BuildState(EntityUid uid, OrganPrinterComponent comp)
    {
        var products = new List<OrganPrinterProduct>();
        foreach (var entry in comp.Entries)
        {
            if (_proto.HasIndex(entry.Product))
                products.Add(new OrganPrinterProduct(entry.Product, entry.Cost, entry.Group));
            else
                Log.Error($"Organ printer {ToPrettyString(uid)} has unknown product {entry.Product}");
        }

        return new OrganPrinterUpdateState(products, _material.GetMaterialAmount(uid, comp.Material), comp.PrintingProduct != null);
    }
}
