// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DeviceLinking.Systems;
using Content.Shared.Botany.Items.Components;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Destructible;
using Content.Shared.Movement.Events;
using Content.Shared.DeviceLinking;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Power;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    public static readonly ProtoId<SourcePortPrototype> ChamberSender = "GeneticsChamberSender";
    public static readonly ProtoId<SinkPortPrototype> ChamberReceiver = "GeneticsChamberReceiver";

    public static readonly ProtoId<SourcePortPrototype> IncubatorSender = "GeneticsIncubatorSender";
    public static readonly ProtoId<SinkPortPrototype> IncubatorReceiver = "GeneticsIncubatorReceiver";

    [Dependency] private DeviceLinkSystem _geneticsLinks = default!;

    private void InitializeDevices()
    {
        SubscribeLocalEvent<GeneticsWorkbenchComponent, MapInitEvent>(OnConsoleMapInit);
        SubscribeLocalEvent<GeneticsWorkbenchComponent, LinkAttemptEvent>(OnConsoleLinkAttempt);
        SubscribeLocalEvent<GeneticsWorkbenchComponent, NewLinkEvent>(OnDeviceLinked);
        SubscribeLocalEvent<GeneticsWorkbenchComponent, PortDisconnectedEvent>(OnDeviceUnlinked);
        SubscribeLocalEvent<GeneticsWorkbenchComponent, AnchorStateChangedEvent>(OnConsoleAnchor);
        SubscribeLocalEvent<GeneticsIncubatorLinkComponent, LinkAttemptEvent>(OnIncubatorLinkAttempt);
        SubscribeLocalEvent<GeneticsIncubatorLinkComponent, PowerChangedEvent>(OnIncubatorPower);
        SubscribeLocalEvent<GeneticsChamberComponent, DestructionEventArgs>(OnChamberDestroyed);
        SubscribeLocalEvent<GeneticsChamberComponent, BreakageEventArgs>(OnChamberBroken);
        SubscribeLocalEvent<GeneticsChamberComponent, ContainerRelayMovementEntityEvent>(OnChamberMovement);
        SubscribeLocalEvent<GeneticsChamberComponent, LinkAttemptEvent>(OnChamberLinkAttempt);
        SubscribeLocalEvent<GeneticsChamberComponent, InteractUsingEvent>(OnSeedInsert);
        SubscribeLocalEvent<GeneticsChamberComponent, ContainerIsInsertingAttemptEvent>(OnInsertAttempt);
        SubscribeLocalEvent<GeneticsChamberComponent, ContainerIsRemovingAttemptEvent>(OnRemoveAttempt);
        SubscribeLocalEvent<GeneticsChamberComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<GeneticsChamberComponent, EntRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<GeneticsChamberComponent, PowerChangedEvent>(OnChamberPower);
        SubscribeLocalEvent<GeneticsChamberComponent, AnchorStateChangedEvent>(OnChamberAnchor);
        SubscribeLocalEvent<GeneticsChamberComponent, GetVerbsEvent<AlternativeVerb>>(OnChamberVerbs);
    }

    private void OnConsoleMapInit(Entity<GeneticsWorkbenchComponent> console, ref MapInitEvent args)
    {
        if (console.Comp.Botanical)
        {
            console.Comp.ChamberEntity = console.Owner;
            Comp<GeneticsChamberComponent>(console).Console = console.Owner;
            return;
        }

        if (!TryComp<DeviceLinkSourceComponent>(console.Owner, out var ports))
            return;

        foreach (var pad in _geneticsLinks.GetLinkedSinks((console.Owner, ports), ForensicsSender))
        {
            if (TryComp<GeneticReconstructorComponent>(pad, out var link) && link.Console == null)
            {
                LinkProjector(console, (pad, link));
                break;
            }
        }

        foreach (var printer in _geneticsLinks.GetLinkedSinks((console.Owner, ports), IncubatorSender))
        {
            if (TryComp<GeneticsIncubatorLinkComponent>(printer, out var link) && link.Console == null)
            {
                PairIncubator(console, (printer, link));
                break;
            }
        }

        foreach (var chamber in _geneticsLinks.GetLinkedSinks((console.Owner, ports), ChamberSender))
        {
            if (TryComp<GeneticsChamberComponent>(chamber, out var receiver) && receiver.Console == null)
            {
                PairDevices(console, (chamber, receiver));
                break;
            }
        }
    }

    private void OnConsoleLinkAttempt(Entity<GeneticsWorkbenchComponent> console, ref LinkAttemptEvent args)
    {
        if (args.SourcePort == ForensicsSender.Id && (args.SinkPort != ForensicsReceiver.Id ||
            !HasComp<GeneticReconstructorComponent>(args.Sink) || console.Comp.Reconstructor != null))
            args.Cancel();

        if (args.SourcePort == IncubatorSender.Id && (args.SinkPort != IncubatorReceiver.Id ||
            !HasComp<GeneticsIncubatorLinkComponent>(args.Sink) || console.Comp.Incubator != null))
            args.Cancel();

        if (args.SourcePort == ChamberSender.Id && (args.SinkPort != ChamberReceiver.Id ||
            !HasComp<GeneticsChamberComponent>(args.Sink) || console.Comp.ChamberEntity != null))
            args.Cancel();
    }

    private void OnIncubatorPower(Entity<GeneticsIncubatorLinkComponent> machine, ref PowerChangedEvent args) =>
        RefreshIncubator(machine.Owner);

    internal void RefreshIncubator(EntityUid machine)
    {
        if (TryComp<GeneticsIncubatorLinkComponent>(machine, out var link) && link.Console is { } console &&
            TryComp<GeneticsWorkbenchComponent>(console, out var lab) && lab.Incubator == machine)
            Refresh((console, lab), advance: false);
    }

    private void OnIncubatorLinkAttempt(Entity<GeneticsIncubatorLinkComponent> machine, ref LinkAttemptEvent args)
    {
        if (args.SinkPort == IncubatorReceiver.Id && (args.SourcePort != IncubatorSender.Id ||
            !HasComp<GeneticsWorkbenchComponent>(args.Source) || machine.Comp.Console != null))
            args.Cancel();
    }

    private void PairIncubator(Entity<GeneticsWorkbenchComponent> lab, Entity<GeneticsIncubatorLinkComponent> machine)
    {
        lab.Comp.Incubator = machine.Owner;
        machine.Comp.Console = lab.Owner;
        Refresh(lab);
    }

    private void OnChamberLinkAttempt(Entity<GeneticsChamberComponent> chamber, ref LinkAttemptEvent args)
    {
        if (args.SinkPort == ChamberReceiver.Id && (args.SourcePort != ChamberSender.Id ||
            !HasComp<GeneticsWorkbenchComponent>(args.Source) || chamber.Comp.Console != null))
            args.Cancel();
    }

    private void OnDeviceLinked(Entity<GeneticsWorkbenchComponent> console, ref NewLinkEvent args)
    {
        if (args.SourcePort == ForensicsSender.Id && args.SinkPort == ForensicsReceiver.Id &&
            TryComp<GeneticReconstructorComponent>(args.Sink, out var pad))
            LinkProjector(console, (args.Sink, pad));

        if (args.SourcePort == IncubatorSender.Id && args.SinkPort == IncubatorReceiver.Id &&
            TryComp<GeneticsIncubatorLinkComponent>(args.Sink, out var link))
            PairIncubator(console, (args.Sink, link));

        if (args.SourcePort == ChamberSender.Id && args.SinkPort == ChamberReceiver.Id &&
            TryComp<GeneticsChamberComponent>(args.Sink, out var chamber))
            PairDevices(console, (args.Sink, chamber));
    }

    private void PairDevices(Entity<GeneticsWorkbenchComponent> console, Entity<GeneticsChamberComponent> chamber)
    {
        console.Comp.ChamberEntity = chamber.Owner;
        chamber.Comp.Console = console.Owner;
        SubjectChanged(console);
    }

    private void OnDeviceUnlinked(Entity<GeneticsWorkbenchComponent> console, ref PortDisconnectedEvent args)
    {
        if (args.Port == ForensicsSender.Id)
        {
            UnlinkProjector(console);
            return;
        }

        if (args.Port == IncubatorSender.Id)
        {
            if (TryComp<GeneticsIncubatorLinkComponent>(console.Comp.Incubator, out var link) && link.Console == console.Owner)
                link.Console = null;
            console.Comp.Incubator = null;
            if (!TerminatingOrDeleted(console))
                Refresh(console);
            return;
        }

        if (args.Port != ChamberSender.Id)
            return;

        InterruptCorrection(Occupant(console.Comp.ChamberEntity));
        if (TryComp<GeneticsChamberComponent>(console.Comp.ChamberEntity, out var chamber) && chamber.Console == console.Owner)
        {
            chamber.Locked = false;
            chamber.Console = null;
        }
        console.Comp.ChamberEntity = null;
        if (!TerminatingOrDeleted(console))
            SubjectChanged(console);
    }

    private LocId? ChamberStatus(Entity<GeneticsWorkbenchComponent> console)
    {
        if (console.Comp.Botanical)
            return Transform(console).Anchored && _power.IsPowered(console) ? null : "genetics-chamber-unpowered";

        if (console.Comp.ChamberEntity is not { } chamber || TerminatingOrDeleted(chamber) ||
            !TryComp<GeneticsChamberComponent>(chamber, out var receiver) || receiver.Console != console.Owner)
            return "genetics-chamber-unlinked";

        if (!TryComp<DeviceLinkSourceComponent>(console.Owner, out var ports))
            return "genetics-chamber-unlinked";
        if (!Transform(chamber).Anchored || !_transform.GetMapCoordinates(console.Owner).InRange(_transform.GetMapCoordinates(chamber), ports.Range))
            return "genetics-chamber-out-of-range";

        return _power.IsPowered(chamber) ? null : "genetics-chamber-unpowered";
    }

    private EntityUid? Subject(Entity<GeneticsWorkbenchComponent> console) =>
        ChamberStatus(console) == null && Occupant(console.Comp.ChamberEntity) is { } subject && !GeneticsExcluded(subject)
            ? subject
            : null;

    private EntityUid? Occupant(EntityUid? chamber) => chamber is { } uid &&
        _containers.TryGetContainer(uid, GeneticsChamberComponent.Slot, out var slot) && slot is ContainerSlot container
            ? container.ContainedEntity : null;

    private void OnSeedInsert(Entity<GeneticsChamberComponent> chamber, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<GeneticsWorkbenchComponent>(chamber, out var lab) || !lab.Botanical ||
            !CanOperate((chamber.Owner, lab), GeneticsUiKey.Laboratory, args.User) || !HasComp<SeedComponent>(args.Used) || EntityManager.IsQueuedForDeletion(args.Used) ||
            !_containers.TryGetContainer(chamber.Owner, GeneticsChamberComponent.Slot, out var slot))
            return;

        args.Handled = _containers.Insert(args.Used, slot);
    }

    private string ToggleChamberLock(Entity<GeneticsWorkbenchComponent> lab, EntityUid actor)
    {
        if (!TryComp<GeneticsChamberComponent>(lab.Comp.ChamberEntity, out var chamber) ||
            chamber.Console != lab.Owner || Occupant(lab.Comp.ChamberEntity) == actor)
            return "genetics-unavailable";

        chamber.Locked = !chamber.Locked;
        _logs.Add(Content.Shared.Database.LogType.Action, Content.Shared.Database.LogImpact.Medium,
            $"{ToPrettyString(actor)} set chamber lock on {ToPrettyString(lab.Owner)} to {chamber.Locked}");
        return chamber.Locked ? "genetics-locked" : "genetics-unlocked";
    }

    private void ReleaseLock(Entity<GeneticsWorkbenchComponent> console)
    {
        if (TryComp<GeneticsChamberComponent>(console.Comp.ChamberEntity, out var chamber))
            chamber.Locked = false;
    }

    private void OnRemoveAttempt(Entity<GeneticsChamberComponent> chamber, ref ContainerIsRemovingAttemptEvent args)
    {
        if (args.Container.ID == GeneticsChamberComponent.Slot && chamber.Comp.Locked && !chamber.Comp.Remodeling &&
            !TerminatingOrDeleted(chamber.Owner) && !TerminatingOrDeleted(args.EntityUid))
            args.Cancel();
    }

    private void OnInsertAttempt(Entity<GeneticsChamberComponent> chamber, ref ContainerIsInsertingAttemptEvent args)
    {
        if (args.Container.ID != GeneticsChamberComponent.Slot)
            return;

        if (chamber.Comp.Locked && !chamber.Comp.Remodeling)
        {
            args.Cancel();
            return;
        }

        var botanical = CompOrNull<GeneticsWorkbenchComponent>(chamber)?.Botanical == true;
        if (TryComp<SeedComponent>(args.EntityUid, out var seed))
        {
            if (!botanical || CropLine(seed) == 0 && !_geneticBotany.CanEditSeed(seed))
                args.Cancel();
            return;
        }

        if (botanical || GeneticsExcluded(args.EntityUid) || !HasComp<HumanoidAppearanceComponent>(args.EntityUid) &&
            !IsSubject(args.EntityUid) && !IsMorphogenicDonor(args.EntityUid))
            args.Cancel();
    }

    private void OnInserted(Entity<GeneticsChamberComponent> chamber, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID != GeneticsChamberComponent.Slot)
            return;

        if (!HasComp<SeedComponent>(args.Entity) && !GeneticsExcluded(args.Entity))
            GetGenome(args.Entity);
        _appearance.SetData(chamber.Owner, GeneticsVisuals.Occupied, true);
        RefreshConnectedConsole(chamber.Comp);
    }

    private void OnRemoved(Entity<GeneticsChamberComponent> chamber, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != GeneticsChamberComponent.Slot)
            return;

        InterruptCorrection(args.Entity);
        _appearance.SetData(chamber.Owner, GeneticsVisuals.Occupied, false);
        RefreshConnectedConsole(chamber.Comp);
    }

    private void OnChamberDestroyed(EntityUid uid, GeneticsChamberComponent chamber, DestructionEventArgs args)
        => EvacuateChamber(uid, chamber);

    private void OnChamberBroken(EntityUid uid, GeneticsChamberComponent chamber, BreakageEventArgs args)
        => EvacuateChamber(uid, chamber);

    private void EvacuateChamber(EntityUid uid, GeneticsChamberComponent chamber)
    {
        chamber.Locked = false;
        if (Occupant(uid) is { } patient)
            _containers.RemoveEntity(uid, patient);
    }

    private void OnChamberMovement(Entity<GeneticsChamberComponent> chamber, ref ContainerRelayMovementEntityEvent args)
    {
        if (chamber.Comp.Locked || Occupant(chamber.Owner) != args.Entity)
            return;

        EntityManager.System<Content.Shared.Climbing.Systems.ClimbSystem>().ForciblySetClimbing(args.Entity, chamber.Owner);
        _containers.RemoveEntity(chamber.Owner, args.Entity);
    }

    private void OnChamberPower(Entity<GeneticsChamberComponent> chamber, ref PowerChangedEvent args)
    {
        if (!args.Powered)
        {
            chamber.Comp.Locked = false;
            InterruptCorrection(Occupant(chamber.Owner));
        }
        RefreshConnectedConsole(chamber.Comp);
    }

    private void OnChamberAnchor(Entity<GeneticsChamberComponent> chamber, ref AnchorStateChangedEvent args)
    {
        chamber.Comp.Locked = false;
        RefreshConnectedConsole(chamber.Comp);
    }

    private void OnConsoleAnchor(Entity<GeneticsWorkbenchComponent> console, ref AnchorStateChangedEvent args)
    {
        ReleaseLock(console);
        SubjectChanged(console);
    }

    private void OnChamberVerbs(Entity<GeneticsChamberComponent> chamber, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (chamber.Comp.Locked || !args.CanAccess || !args.CanInteract || Occupant(chamber.Owner) is not { } patient)
            return;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString(HasComp<SeedComponent>(patient) ? "genetics-seed-eject" : "genetics-eject"),
            Act = () => _containers.RemoveEntity(chamber.Owner, patient),
        });
    }

    private void RefreshConnectedConsole(GeneticsChamberComponent chamber)
    {
        if (chamber.Console is { } console && !TerminatingOrDeleted(console) && TryComp<GeneticsWorkbenchComponent>(console, out var workbench))
            SubjectChanged((console, workbench));
    }
}
