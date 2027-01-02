// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Administration.Logs;
using Content.Server.Power.EntitySystems;
using Content.Server.Station.Systems;
using Content.Shared.Access.Systems;
using Content.Shared.Botany.Items.Components;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Emag.Systems;
using Content.Shared.Humanoid;
using Content.Shared.Power;
using Content.Shared.Speech;
using Content.Shared.UserInterface;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem : EntitySystem
{
    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private IAdminLogManager _logs = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private StationSystem _station = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<GeneticPrimateComponent, Content.Shared.Chemistry.EntitySystems.SolutionContainerChangedEvent>(OnPrimateDose);
        SubscribeLocalEvent<PendingPlantRecoveryComponent, Robust.Shared.Player.PlayerAttachedEvent>(OnRecoveryAttached);
        SubscribeLocalEvent<GeneticsWorkbenchComponent, BoundUserInterfaceMessageAttempt>(OnInputAttempt);
        SubscribeLocalEvent<GeneticsWorkbenchComponent, BoundUIOpenedEvent>(OnOpen);
        SubscribeLocalEvent<GeneticsWorkbenchComponent, BoundUIClosedEvent>(OnClose);
        SubscribeLocalEvent<GeneticsWorkbenchComponent, GeneticsMessage>(OnCommand);
        SubscribeLocalEvent<GeneticsWorkbenchComponent, GeneticPulseAimEvent>(OnPulseAimed);
        SubscribeLocalEvent<GeneticsWorkbenchComponent, GotEmaggedEvent>(OnEmag);
        SubscribeLocalEvent<GeneticsWorkbenchComponent, GetVerbsEvent<AlternativeVerb>>(OnVerbs);
        SubscribeLocalEvent<GeneticsWorkbenchComponent, PowerChangedEvent>(OnPower);
        SubscribeLocalEvent<GeneticHulkComponent, AccentGetEvent>(OnHulkSpeech);
        SubscribeLocalEvent<GeneticHulkMouseComponent, MapInitEvent>(OnHulkMouseSpawn);
        InitializeDevices();
        InitializeGenome();
        InitializeDoses();
        InitializeResearch();
        InitializeAbilities();
        InitializeInheritance();
        InitializeCranialAnatomy();
        InitializeOverload();
        SubscribeLocalEvent<GenomeComponent, Content.Shared.Eye.Blinding.Systems.GetBlurEvent>(OnWithdrawalBlur);
        InitializeSpecialTraits();
    }

    private void SubjectChanged(Entity<GeneticsWorkbenchComponent> ent)
    {
        ClearPulse(ent);
        ent.Comp.Public.Pulse = ent.Comp.Covert.Pulse = null;
        ent.Comp.Public.Isolated = ent.Comp.Covert.Isolated = null;
        ent.Comp.Public.Inspected = null;
        ent.Comp.Public.Status = ent.Comp.Covert.Status = "genetics-ready";
        Refresh(ent);
    }

    private void OnOpen(Entity<GeneticsWorkbenchComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (args.UiKey.Equals(GeneticsUiKey.Laboratory))
            UpdateUi(ent, GeneticsUiKey.Laboratory, ent.Comp.Public);
    }

    private void OnClose(Entity<GeneticsWorkbenchComponent> ent, ref BoundUIClosedEvent args)
    {
        if (ent.Comp.PendingPulse is { } pulse && args.UiKey.Equals(pulse.Command.UiKey) &&
            pulse.Command.Actor == args.Actor)
            InterruptPulse(ent);
    }

    private void OnInputAttempt(Entity<GeneticsWorkbenchComponent> ent, ref BoundUserInterfaceMessageAttempt args)
    {
        if (args.UiKey is GeneticsUiKey key && !CanOperate(ent, key, args.Actor))
            args.Cancel();
    }

    private void OnEmag(Entity<GeneticsWorkbenchComponent> ent, ref GotEmaggedEvent args)
    {
        if (ent.Comp.Botanical || args.Handled || (args.Type & EmagType.Interaction) == 0 || ent.Comp.Operator != null)
            return;

        ent.Comp.Operator = args.UserUid;
        args.Handled = true;
        _logs.Add(LogType.Action, LogImpact.Medium, $"Genetics service interface unlocked by {ToPrettyString(args.UserUid)} at {ToPrettyString(ent.Owner)}");
    }

    private bool CanOperate(Entity<GeneticsWorkbenchComponent> ent, GeneticsUiKey key, EntityUid actor)
    {
        return _power.IsPowered(ent.Owner) && Transform(ent).Anchored &&
               (key == GeneticsUiKey.Covert
                   ? !ent.Comp.Botanical && ent.Comp.Operator == actor
                   : _access.IsAllowed(actor, ent.Owner));
    }

    private void OnVerbs(Entity<GeneticsWorkbenchComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !CanOperate(ent, GeneticsUiKey.Covert, args.User))
            return;

        var actor = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("genetics-service"),
            Act = () => _ui.TryOpenUi(ent.Owner, GeneticsUiKey.Covert, actor),
        });
    }

    private void OnPower(Entity<GeneticsWorkbenchComponent> ent, ref PowerChangedEvent args)
    {
        if (!args.Powered)
        {
            InterruptPulse(ent);
            StopProjection(ent);
            ReleaseLock(ent);
            InterruptCorrection(Occupant(ent.Comp.ChamberEntity));
            if (!ent.Comp.Botanical)
                _ui.CloseUi(ent.Owner, GeneticsUiKey.Covert);
        }
        else
            Refresh(ent);
    }

    private void OnCommand(Entity<GeneticsWorkbenchComponent> ent, ref GeneticsMessage args)
    {
        if (args.Trait is { Length: > 128 } || args.Tissue is { Product: null or { Length: 0 or > 128 } } ||
            args.Contour is { Length: > 128 } || args.Pigment is { Length: > 128 } ||
            args.UiKey is not GeneticsUiKey key ||
            !_ui.IsUiOpen(ent.Owner, key, args.Actor) ||
            !CanOperate(ent, key, args.Actor))
            return;

        var covert = key == GeneticsUiKey.Covert;
        var session = covert ? ent.Comp.Covert : ent.Comp.Public;
        if (args.Action == GeneticsAction.Snapshot)
        {
            UpdateUi(ent, key, session);
            return;
        }

        if (ent.Comp.Botanical)
        {
            if (covert || args.Action is not (GeneticsAction.PulseSegment or GeneticsAction.PairPlantFragment or
                GeneticsAction.Eject or GeneticsAction.DeliverCrop))
                return;
        }
        else if (args.Action is GeneticsAction.DeliverCrop or GeneticsAction.PairPlantFragment)
            return;

        if (args.Revision != ent.Comp.Revision)
        {
            Refresh(ent, advance: false);
            return;
        }

        if (ent.Comp.PendingPulse != null && args.Action != GeneticsAction.Eject)
        {
            Refresh(ent, advance: false);
            return;
        }

        if (args.Action is GeneticsAction.AlignFragment or GeneticsAction.CheckAlignment or GeneticsAction.PairPlantFragment)
        {
            if (covert)
                return;
            if (args.Action != GeneticsAction.PairPlantFragment)
                AlignFragment(ent, args);
            else if (Subject(ent) is { } packet && TryComp<SeedComponent>(packet, out var seed))
                PairPlantFragment(ent, packet, seed, args.Segment, args.Digit);
            return;
        }

        if (!covert && args.Action is GeneticsAction.ProjectSample or GeneticsAction.CompareSamples or
            GeneticsAction.ClearSamples or GeneticsAction.SeparateSamples)
        {
            session.Status = ProcessEvidence(ent, args);
            if (ChamberStatus(ent) != null)
                _popup.PopupEntity(Loc.GetString(session.Status), ent.Owner, args.Actor);
            Refresh(ent);
            return;
        }

        if (args.Action is not (GeneticsAction.GrowVoiceBrain or GeneticsAction.GrowTissue or GeneticsAction.EjectBiomass)
            && ChamberStatus(ent) is { } unavailable)
        {
            session.Status = unavailable;
            Refresh(ent);
            return;
        }

        var target = Subject(ent);
        if (args.Action is GeneticsAction.PulseSegment or GeneticsAction.ExtractVoice && target is { } pulsePatient)
        {
            StartPulse(ent, pulsePatient, args);
            return;
        }

        // The chamber has one slot. A packet is never a medical or transfer target.
        if (HasComp<SeedComponent>(target) && args.Action != GeneticsAction.Eject)
            target = null;

        session.Status = (LocId) (args.Action switch
        {
            GeneticsAction.AdvanceRequest or GeneticsAction.CancelRequest when !covert => ChangeRequest(ent, args),
            GeneticsAction.GrowShell when !covert => OrderShell(ent, args),
            GeneticsAction.GrowVoiceBrain when !covert => GrowVoiceBrain(ent, args.Actor),
            GeneticsAction.GrowTissue when !covert && args.Tissue is { } tissue => _incubator.GrowTissue(ent, tissue),
            GeneticsAction.EjectBiomass when !covert => _incubator.EjectBiomass(ent),
            GeneticsAction.AwakenPet when !covert && target is { } pet => AwakenPet(ent, pet, args.Actor),
            GeneticsAction.PrintTrace when !covert && target is { } carrier => PrintTrace(ent, carrier, args),
            GeneticsAction.DeliverCrop when !covert => DeliverCrop(ent, args.Actor),
            GeneticsAction.DepositProfile or GeneticsAction.RecallProfile or GeneticsAction.RemoveTrophy or
                GeneticsAction.PrintTemporary when !covert => ManageBank(ent, args, target),
            GeneticsAction.ExamineRegulation when !covert && target is { } subject =>
                ExamineRegulation(ent, subject),
            GeneticsAction.CorrectDependence when !covert && target is { } candidate =>
                StartCorrection(ent, candidate, args.Trait),
            GeneticsAction.InjectMedication when !covert && target is { } patient =>
                InjectMedication(ent, args.Actor, patient, args.Dose),
            GeneticsAction.ScanGenome or GeneticsAction.ClearGenome or GeneticsAction.ExportGenome or
            GeneticsAction.RewriteGenome or
            GeneticsAction.PrintGenomeGraft =>
                HandleRecord(ent, args.Actor, target, args, covert),
            GeneticsAction.Grow when !covert && target is { } patient && GetGenome(patient).Active.Contains(ScaffoldTrait) =>
                GrowGraft(ent, args.Actor, patient, args.Layer),
            GeneticsAction.Pigment when !covert && target is { } patient =>
                Pigment(args.Actor, patient, args.Layer, args.Pigment),
            GeneticsAction.SkinPigment or GeneticsAction.HairGradient when !covert && target is { } patient =>
                PigmentWhole(args.Actor, patient, args.Pigment, gradient: args.Action == GeneticsAction.HairGradient),
            GeneticsAction.Contour when !covert && target is { } patient =>
                Contour(args.Actor, patient, args.Layer, args.Contour),
            GeneticsAction.ToggleLock when !covert => ToggleChamberLock(ent, args.Actor),
            GeneticsAction.Eject when target is { } patient => Eject(ent, patient),
            _ => "genetics-unavailable",
        });

        Refresh(ent);
    }

    private string Eject(Entity<GeneticsWorkbenchComponent> machine, EntityUid patient)
    {
        return machine.Comp.ChamberEntity is { } chamber && _containers.RemoveEntity(chamber, patient)
            ? "genetics-ready"
            : "genetics-unavailable";
    }

    private void Refresh(Entity<GeneticsWorkbenchComponent> ent, bool advance = true)
    {
        if (advance)
            ent.Comp.Revision++;

        UpdateUi(ent, GeneticsUiKey.Laboratory, ent.Comp.Public);
        if (!ent.Comp.Botanical)
            UpdateUi(ent, GeneticsUiKey.Covert, ent.Comp.Covert);
    }

    private void UpdateUi(Entity<GeneticsWorkbenchComponent> ent, GeneticsUiKey key, GeneticLabSession session)
    {
        if (!_ui.IsUiOpen(ent.Owner, key))
            return;

        var covert = key == GeneticsUiKey.Covert;
        var archive = Archive(ent.Owner);
        var chamberStatus = ChamberStatus(ent);
        ent.Comp.LastChamberStatus = chamberStatus;
        var patient = chamberStatus == null ? Occupant(ent.Comp.ChamberEntity) : null;
        PlantGenomeInfo? plant = null;
        string[] segments = [];
        if (patient is { } packet && TryComp<SeedComponent>(packet, out var seed))
        {
            if (!covert)
            {
                var genes = PlantGenome(packet, seed);
                segments = genes.Codes.Select(code => code.ToString("X8")).ToArray();
                plant = new PlantGenomeInfo(GetNetEntity(packet), Name(packet), CropLine(seed),
                    genes.KnownLines.ToArray(), genes.Probe, _geneticBotany.InspectSeed(packet, seed));
            }
            patient = null;
        }

        if (ent.Comp.Botanical)
        {
            ent.Comp.LastPulseHeat = ReadPulseHeat(ent.Comp, _timing.CurTime);
            _ui.SetUiState(ent.Owner, key, new GeneticsState(ent.Comp.Revision, null, 0, 0, chamberStatus ?? session.Status,
                false, _timing.CurTime >= ent.Comp.NextPrint, GeneticLineage.None, GeneticLineage.None, [], 0, 0,
                segments: segments, pulse: session.Pulse, pulseHeat: ent.Comp.LastPulseHeat,
                deliveries: archive.Deliveries.ToArray(), plant: plant, botanical: true));
            return;
        }

        var vitals = ReadVitals(patient);
        ent.Comp.LastVitals = vitals;
        var pulseHeat = ReadPulseHeat(ent.Comp, _timing.CurTime);
        ent.Comp.LastPulseHeat = pulseHeat;
        TryComp<GenomeComponent>(patient, out var genome);
        ent.Comp.LastMedication = ReadMedication(ent.Comp, patient);

        if (patient is { } scanned && CanPulseSubject(scanned, covert))
            segments = covert ? ReadServiceSequence(scanned) : ReadSequence(scanned, session);

        if (!covert)
            ent.Comp.LastIncubator = _incubator.ReadLinked(ent);
        var state = new GeneticsState(
            ent.Comp.Revision, patient is { } uid ? Name(uid) : null,
            genome?.Load ?? 0, genome == null ? 0 : EffectiveTolerance(genome),
            chamberStatus ?? session.Status, !covert && genome?.Active.Contains(ScaffoldTrait) == true,
            chamberStatus == null && _timing.CurTime >= ent.Comp.NextPrint,
            genome?.Affinity ?? GeneticLineage.None, genome?.Sensitivity ?? GeneticLineage.None,
            archive.Samples.Values.Distinct().OrderBy(kind => kind).ToArray(), archive.Samples.Count,
            genome?.Strain ?? 0,
            (covert ? ent.Comp.CovertRecords : ent.Comp.Records).Select(record => InspectRecord(record, covert)).ToArray(),
            genome?.Barcode ?? string.Empty,
            patient is { } body ? MeasureAnatomy(body) : default, patient is { } specimen && CanRewriteAnatomy(specimen),
            GetNetEntity(patient),
            segments,
            vitals, ent.Comp.ResonanceCharges,
            !covert && patient is { } living && CanResonate(living),
            genome == null ? 0 : RemainingSeconds(genome.BufferUntil),
            genome?.ConversionAt is { } conversion ? RemainingSeconds(conversion) : 0,
            genome?.SequenceLayoutSeed.GetHashCode() ?? 0,
            session.Pulse, pulseHeat, ent.Comp.Syringes, ent.Comp.Disks, ent.Comp.LastMedication, session.Isolated,
            covert ? [] : archive.Profiles.Keys.ToArray(),
            covert ? [] : archive.Profiles.Values.Select(record => $"{record.Label} · {record.Barcode}").ToArray(),
            covert || genome == null ? [] : genome.Active.Where(id => _prototypes.Index(id).TrophyAnalog != null)
                .Select(id => id.Id).OrderBy(id => id).ToArray(),
            !covert && patient is { } affected && TryComp<GeneticExposureComponent>(affected, out var exposure)
                ? exposure.Incident.ToString().ToLowerInvariant() : null,
            archive.Adaptations.Count, genome?.ConflictSince != null,
            covert || genome == null ? [] : TrialGenes(genome).ToArray(), archive.Deliveries.ToArray(), ent.Comp.Upgrades,
            covert ? null : ent.Comp.LastSpecimen, genome?.Suppressed.Select(id => id.Id).ToArray(),
            covert ? [] : genome?.Identified.ToArray(), genome == null ? 0 : genome.Traces.Count - genome.Identified.Count,
            genome?.Generation ?? 0, genome?.Drift ?? 0, archive.Achievements.Count,
            !covert && patient is { } candidate && EligiblePet(candidate), genome?.TissueAge ?? 0,
            covert ? [] : archive.Requests.Select(pair =>
                new GeneticsRequestInfo(pair.Key, pair.Value.Summary, pair.Value.Stage)).ToArray(), plant,
            covert ? null : ReadVoices(ent, patient), covert ? null : ent.Comp.LastIncubator,
            covert || genome == null ? [] : ReadDependence(genome),
            covert ? null : ReadForensics(ent), venusSample: covert ? null : archive.VenusSample,
            inspected: patient != null && !covert && session.Inspected == patient,
            locked: CompOrNull<GeneticsChamberComponent>(ent.Comp.ChamberEntity)?.Locked == true,
            voiceAddress: !covert && patient is { } host && IsMorphogenicDonor(host) && Captives(host).Any()
                ? MorphogenicAddress(host) : -1);

        if (covert && ent.Comp.Operator is { } actor)
            _ui.ServerSendUiMessage(ent.Owner, key, new GeneticsPrivateStateMessage(state), actor);
        else if (!covert)
            _ui.SetUiState(ent.Owner, key, state);
    }
}




