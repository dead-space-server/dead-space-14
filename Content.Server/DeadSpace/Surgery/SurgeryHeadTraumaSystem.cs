// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.DeadSpace.Body.Neurology;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Body.Neurology;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Gibbing;
using Content.Shared.Storage;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Player;

namespace Content.Server.DeadSpace.Surgery;

[RegisterComponent]
public sealed partial class CorticalContactsComponent : Component
{
    public Dictionary<EntityUid, BrainPoint> Items = new();
}

[RegisterComponent]
public sealed partial class NeuroStrokeComponent : Component
{
    public EntityUid Organ;
    public EntityUid Tool;
    public SurgeryStage Stage;
    public TimeSpan Start;
    public NeuroStroke Stroke = default!;
}

[RegisterComponent]
public sealed partial class CircuitSolderComponent : Component
{
    public EntityUid Organ;
    public EntityUid Iron;
    public EntityUid Spool;
    public SurgeryStage Stage;
    public BrainPoint Point;
    public TimeSpan Start;
    public TimeSpan? Feed;
}

public sealed partial class SurgerySystem
{
    [Dependency] private NeurologySystem _neurology = default!;
    [Dependency] private SharedContainerSystem _contacts = default!;
    [Dependency] private SharedStorageSystem _neuralStorage = default!;
    private const string ContactSlot = "cortical-electrodes";

    private void InitializeNeurology()
    {
        SubscribeNetworkEvent<NeuroContactMessage>(OnContact);
        SubscribeLocalEvent<SurgerySiteComponent, ProcessorFaultChangedEvent>(OnProcessorChanged);
        SubscribeLocalEvent<CorticalContactsComponent, EntRemovedFromContainerMessage>(OnElectrodeRemoved);
        SubscribeLocalEvent<CorticalContactsComponent, BeingGibbedEvent>(OnElectrodeSpill);
    }

    private string RemoveContactsHint(EntityUid uid) => Machine(uid) ? "neuro-unclip-first" : "neuro-remove-first";

    private void OnProcessorChanged(Entity<SurgerySiteComponent> ent, ref ProcessorFaultChangedEvent args)
    {
        if (Exposed(ent, ent.Comp))
            RefreshBrainViews(ent, ent.Comp);
    }

    private void RefreshBrainViews(EntityUid patient, SurgerySiteComponent site, EntityUid? actor = null)
    {
        var query = EntityQueryEnumerator<SurgeryFocusComponent>();
        while (query.MoveNext(out var user, out var focus))
        {
            if (user == actor || focus.Patient != patient || TerminatingOrDeleted(user))
                continue;
            if (actor != null && focus.BrainRevision == site.Revision
                || focus.BrainRevision == null && !Exposed(patient, site))
                continue;
            if (!Near(user, patient) || !_interaction.InRangeUnobstructed(user, patient, OperatingRange))
                continue;

            SendBoard(patient, user, site, Held(user), string.Empty, false);
        }
    }

    private bool IsCircuitTool(EntityUid patient, SurgerySiteComponent site, EntityUid tool)
        => site.Zone == LimbZone.Torso && Machine(patient) && Exposed(patient, site)
            && NeuroTools.CanUse(EntityManager, _tags, tool, BrainShape.Processor);

    private bool UseNeuralTool(EntityUid patient, EntityUid user, EntityUid tool)
    {
        var dedicated = HasComp<NeuroToolComponent>(tool);
        if (!TryComp<SurgerySiteComponent>(patient, out var site) || !Exposed(patient, site))
            return dedicated;
        if (NeuroTools.Identify(EntityManager, _tags, tool) is not { } kind
            || _neurology.Tissue(patient) is not { } brain)
            return dedicated;
        if (!NeuroTools.Fits(kind, brain.Shape))
        {
            if (dedicated)
                _popup.PopupEntity(Loc.GetString("neuro-incompatible"), patient, user);
            return dedicated;
        }

        Send(patient, user, site, tool, string.Empty, true);
        return true;
    }

    private void OnElectrodeSpill(Entity<CorticalContactsComponent> ent, ref BeingGibbedEvent args)
    {
        foreach (var item in ent.Comp.Items.Keys)
            args.Giblets.Add(item);
    }

    private void OnElectrodeRemoved(Entity<CorticalContactsComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID == ContactSlot)
            ent.Comp.Items.Remove(args.Entity);
    }

    private bool Wired(EntityUid uid) => TryComp<CorticalContactsComponent>(uid, out var contacts) && contacts.Items.Count > 0;

    internal bool Exposed(EntityUid uid, SurgerySiteComponent site)
    {
        return OperatingPosition.Allowed(EntityManager, uid, site.Zone) && BrainUncovered(uid, site);
    }

    internal bool BrainUncovered(EntityUid uid, SurgerySiteComponent site)
    {
        if (site.Done || site.Back || site.Part.Length != 0 || !OpenCavity(site))
            return false;
        if (!_neurology.HasBrainAnatomy(uid))
            return false;
        var core = Machine(uid);
        if (site.Zone != (core ? LimbZone.Torso : LimbZone.Head))
            return false;
        foreach (var layer in site.Layers)
        {
            if (layer.Kind is SurgeryLayerKind.Skin or SurgeryLayerKind.Bone && !layer.Retracted)
                return false;
        }
        return !OrganMissing(uid, core ? LimbOrgan.Core : LimbOrgan.Brain);
    }

    internal BrainView? ViewBrain(EntityUid uid, SurgerySiteComponent site)
    {
        if (!Exposed(uid, site) || _neurology.Tissue(uid) is not { } brain)
            return null;

        var head = CompOrNull<CranialComponent>(uid);
        return new BrainView
        {
            Shape = brain.Shape,
            Palette = brain.Palette,
            Contacts = CompOrNull<CorticalContactsComponent>(uid)?.Items.Values.ToArray() ?? [],
            Damage = brain.Damage.ToArray(),
            Shorts = brain.Shorts,
            Hot = brain.Hot,
            EmptySockets = brain.EmptySockets,
            Blood = head?.Blood.ToArray() ?? new byte[BrainMap.Count],
            Bleeding = head?.Bleeding ?? 0,
            Swelling = head?.Swelling.ToArray() ?? new byte[BrainMap.Count],
            Pressure = head?.Pressure ?? 0,
        };
    }

    internal bool MayTouch(EntityUid uid, EntityUid user, EntityUid tool, SurgeryStage stage)
    {
        return user != uid && Held(user) == tool
            && TryComp<SurgerySiteComponent>(uid, out var site) && stage == SurgeryStage.From(site)
            && CanOperate(uid) && !HasComp<SurgeryProneComponent>(uid)
            && Exposed(uid, site) && _neurology.Tissue(uid) is { } brain
            && NeuroTools.CanUse(EntityManager, _tags, tool, brain.Shape)
            && !Covered(uid, site.Zone, site.Part, site.Queued)
            && !_combat.IsInCombatMode(user) && _interaction.InRangeUnobstructed(user, uid);
    }

    private void OnContact(NeuroContactMessage msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is { } user)
            Contact(user, msg, _timing.CurTime);
    }

    internal void Contact(EntityUid user, NeuroContactMessage msg, TimeSpan now)
    {
        if (!TryGetEntity(msg.Patient, out var patient) || !TryGetEntity(msg.Tool, out var item)
            || !MayTouch(patient.Value, user, item.Value, msg.Stage)
            || NeuroTools.Identify(EntityManager, _tags, item.Value) != msg.Mode
            || _neurology.Organ(patient.Value) is not { } organ
            || _neurology.Tissue(patient.Value) is not { } brain)
            return;

        var uid = patient.Value;
        var tool = item.Value;
        var i = BrainMap.Locate(msg.Point, brain.Shape);
        if (i < 0)
            return;
        var site = Comp<SurgerySiteComponent>(uid);
        string? line;
        if (msg.Solder is { } step)
        {
            if (msg.Mode != NeuroTool.Iron || msg.Motion != NeuroMotion.Touch || brain.Shape != BrainShape.Processor)
                return;
            line = SolderPoint(user, tool, organ, msg.Stage, brain, msg.Point, step, now);
            if (line == null)
                return;
            if (line is "neuro-solder-bad" or "gizmo-solder-cold")
                _neurology.Injure(brain, i, 1);
            _neurology.Refresh(uid, EnsureComp<CranialComponent>(uid), brain);
        }
        else
        {
            if (NeuroStroke.Required(msg.Mode, (brain.Shorts & BrainMap.Bit(i)) != 0))
            {
                var success = Stroke(user, tool, organ, msg, now);
                if (success == null)
                    return;
                if (success.Value)
                    line = TreatPoint(uid, user, tool, msg.Mode, brain, i, msg.Point);
                else if (msg.Mode == NeuroTool.Repair)
                    line = "neuro-gel-retry";
                else
                {
                    _neurology.Injure(brain, i, 1);
                    var head = EnsureComp<CranialComponent>(uid);
                    if (msg.Mode is NeuroTool.Drain or NeuroTool.Seal)
                        head.Bleeding |= BrainMap.Bit(i);
                    _neurology.Refresh(uid, head, brain);
                    line = brain.Shape == BrainShape.Processor ? "neuro-circuit-slip" : "neuro-tissue-slip";
                }
            }
            else if (msg.Motion == NeuroMotion.Touch)
                line = TreatPoint(uid, user, tool, msg.Mode, brain, i, msg.Point);
            else
                return;
        }

        site.Revision++;
        _adminLog.Add(LogType.Surgery, LogImpact.Medium,
            $"{ToPrettyString(user):user} used {ToPrettyString(tool):tool} on {ToPrettyString(uid):target} at {msg.Point} ({line})");
        _popup.PopupEntity(Loc.GetString(line), uid, user);
        Send(uid, user, site, Held(user), string.Empty, false);
    }

    private bool? Stroke(EntityUid user, EntityUid tool, EntityUid organ, NeuroContactMessage msg, TimeSpan now)
    {
        if (!float.IsFinite(msg.Offset.X) || !float.IsFinite(msg.Offset.Y))
            return null;
        if (msg.Motion == NeuroMotion.Start)
        {
            var session = EnsureComp<NeuroStrokeComponent>(user);
            session.Organ = organ;
            session.Tool = tool;
            session.Stage = msg.Stage;
            session.Start = now;
            session.Stroke = new NeuroStroke(msg.Mode, msg.Point);
            return null;
        }

        if (msg.Motion is not (NeuroMotion.Pass or NeuroMotion.Release)
            || !TryComp<NeuroStrokeComponent>(user, out var active)
            || active.Organ != organ || active.Tool != tool || active.Stage != msg.Stage
            || active.Stroke.Point != msg.Point || active.Stroke.Mode != msg.Mode)
            return null;

        var elapsed = (float) (now - active.Start).TotalSeconds;
        if (msg.Motion == NeuroMotion.Pass && elapsed <= NeuroStroke.Timeout && active.Stroke.Pass(msg.Offset))
            return null;
        RemComp<NeuroStrokeComponent>(user);
        return msg.Motion == NeuroMotion.Release && active.Stroke.Finish(msg.Offset, elapsed);
    }

    private string RepairCircuit(EntityUid tool, NeuroTool kind, BrainTissueComponent brain, int i)
    {
        var bit = BrainMap.Bit(i);
        if ((brain.Shorts & bit) != 0)
            return "neuro-live";
        if ((brain.Hot & bit) != 0)
            return "neuro-hot";
        if ((brain.EmptySockets & bit) != 0)
        {
            if (kind != NeuroTool.Chip)
                return "neuro-need-chip";
            brain.EmptySockets &= ~bit;
            brain.Damage[i] = 1;
            QueueDel(tool);
            return "neuro-chip-installed";
        }

        if (kind != NeuroTool.Iron || brain.Damage[i] == 0)
            return "neuro-missed";
        if (brain.Damage[i] == BrainMap.Destroyed)
        {
            brain.EmptySockets |= bit;
            return "neuro-unsoldered";
        }

        return "neuro-solder-start";
    }

    internal string? SolderPoint(EntityUid user, EntityUid tool, EntityUid organ, SurgeryStage stage,
        BrainTissueComponent brain, BrainPoint point, SolderStep step, TimeSpan now)
    {
        if (brain.Shape != BrainShape.Processor || !HasComp<GizmoSolderingIronComponent>(tool) || Held(user) != tool)
            return null;
        var index = BrainMap.Locate(point, brain.Shape);
        if (index < 0)
            return null;
        var bit = BrainMap.Bit(index);
        if (step == SolderStep.Heat)
        {
            RemComp<CircuitSolderComponent>(user);
            if ((brain.Shorts & bit) != 0)
                return "neuro-live";
            if ((brain.Hot & bit) != 0)
                return "neuro-hot";
            if (brain.Damage[index] is 0 or BrainMap.Destroyed)
                return "neuro-missed";
            foreach (var item in _hands.EnumerateHeld(user))
            {
                if (!HasComp<GizmoSolderComponent>(item) || _stack.GetCount(item) == 0)
                    continue;
                var session = EnsureComp<CircuitSolderComponent>(user);
                session.Organ = organ;
                session.Iron = tool;
                session.Spool = item;
                session.Stage = stage;
                session.Point = point;
                session.Start = now;
                return null;
            }
            return "neuro-need-solder";
        }

        if (!TryComp<CircuitSolderComponent>(user, out var joint)
            || joint.Organ != organ || joint.Iron != tool || joint.Stage != stage || joint.Point != point)
            return null;
        if (step == SolderStep.Feed)
        {
            joint.Feed ??= now;
            return null;
        }
        RemComp<CircuitSolderComponent>(user);
        if (step != SolderStep.Lift || brain.Damage[index] is 0 or BrainMap.Destroyed
            || ((brain.Shorts | brain.Hot) & bit) != 0)
            return "neuro-solder-start";
        if (joint.Feed is not { } feed || now - joint.Start > TimeSpan.FromSeconds(4)
            || now - feed < TimeSpan.FromSeconds(0.08))
            return "neuro-solder-bad";
        if (!_hands.EnumerateHeld(user).Contains(joint.Spool) || !_stack.TryUse(joint.Spool, 1))
            return "neuro-need-solder";

        var heating = (float) (feed - joint.Start).TotalSeconds;
        var feeding = (float) (now - feed).TotalSeconds;
        if (GizmoSolder.Quality("signal", heating, feeding) < GizmoNetlist.ColdJoint)
            return heating < 0.48f ? "gizmo-solder-cold" : "neuro-solder-bad";

        brain.Damage[index]--;
        return "neuro-soldered";
    }

    private static bool CloseTo(BrainPoint a, BrainPoint b, int distance)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return dx * dx + dy * dy <= distance * distance;
    }

    internal string TreatPoint(EntityUid uid, EntityUid user, EntityUid tool, NeuroTool kind,
        BrainTissueComponent brain, int i, BrainPoint point)
    {
        if (!NeuroTools.Fits(kind, brain.Shape) || NeuroTools.Identify(EntityManager, _tags, tool) != kind)
            return "neuro-incompatible";
        if (i < 0 || BrainMap.Locate(point, brain.Shape) != i)
            return "neuro-missed";

        var circuit = brain.Shape == BrainShape.Processor;
        var gloves = HasComp<SurgeryOmnitoolComponent>(tool);
        if (gloves && kind is NeuroTool.Electrode or NeuroTool.Repair)
        {
            var supply = Comp<StorageComponent>(tool).StoredItems.Keys.FirstOrDefault(item =>
                !TerminatingOrDeleted(item) && !EntityManager.IsQueuedForDeletion(item)
                && TryComp<NeuroToolComponent>(item, out var consumable) && consumable.Tool == kind);
            if (!supply.IsValid())
                return kind == NeuroTool.Electrode ? "neuro-omni-no-electrode" : "neuro-omni-no-gel";
            tool = supply;
        }

        if (kind is NeuroTool.Electrode or NeuroTool.Forceps or NeuroTool.Clip or NeuroTool.Disconnect)
        {
            var contacts = EnsureComp<CorticalContactsComponent>(uid);
            var slot = _contacts.EnsureContainer<Container>(uid, ContactSlot);
            if (kind is NeuroTool.Electrode or NeuroTool.Clip)
            {
                if (contacts.Items.Count >= BrainMap.Count || contacts.Items.Values.Any(p => CloseTo(p, point, 22))
                    || !_contacts.Insert(tool, slot))
                    return circuit ? "neuro-clip-crowded" : "neuro-crowded";
                contacts.Items.Add(tool, point);
                return circuit ? "neuro-clip-attached" : "neuro-attached";
            }

            var match = contacts.Items.FirstOrDefault(pair => CloseTo(pair.Value, point, 12));
            if (!match.Key.IsValid())
                return "neuro-missed";

            EntityCoordinates? drop = null;
            if (kind == NeuroTool.Forceps && !gloves)
            {
                var offset = new Vector2(match.Value.X, byte.MaxValue - match.Value.Y) / byte.MaxValue - new Vector2(0.5f);
                drop = _transform.GetMoverCoordinates(uid).Offset(offset);
            }

            if (!_contacts.Remove(match.Key, slot, destination: drop))
                return "neuro-missed";
            if (circuit || gloves && !_neuralStorage.Insert(tool, match.Key, out _, user))
                _hands.TryPickupAnyHand(user, match.Key);
            return circuit ? "neuro-clip-removed" : "neuro-removed";
        }

        var head = EnsureComp<CranialComponent>(uid);
        var bit = BrainMap.Bit(i);
        if (kind is NeuroTool.Probe or NeuroTool.Tester)
        {
            if (circuit && (brain.Shorts & bit) != 0)
            {
                brain.Shorts &= ~bit;
                return "neuro-isolated";
            }
            if (brain.Damage[i] == BrainMap.Destroyed)
                return "neuro-silent";
            _neurology.Stimulate(uid, brain, i);
            return circuit ? "neuro-tested" : "neuro-probe";
        }

        if (circuit && kind != NeuroTool.Debugger)
        {
            var result = RepairCircuit(tool, kind, brain, i);
            _neurology.Refresh(uid, head, brain);
            return result;
        }
        var line = "neuro-treated";
        switch (kind)
        {
            case NeuroTool.Debugger:
            case NeuroTool.Pulse:
                if (brain.Damage[i] == BrainMap.Destroyed)
                    return "neuro-silent";
                if (circuit && brain.Damage[i] != 0)
                    return "neuro-repair-first";
                var ev = new BrainTreatmentEvent(i, brain.Functions[i % BrainMap.Half]);
                RaiseLocalEvent(uid, ref ev);
                if (!ev.Treated)
                {
                    var roll = _random.Next(100);
                    if (roll < 45)
                        _neurology.Injure(brain, i, roll < 3 ? 3 : roll < 15 ? 2 : 1);
                }
                line = circuit ? "neuro-debugged" : "neuro-pulse";
                break;
            case NeuroTool.Seal when (head.Bleeding & bit) != 0:
                head.Bleeding &= ~bit;
                break;
            case NeuroTool.Drain when head.Blood[i] > 0 || head.Swelling[i] > 0:
                head.Blood[i] = head.Swelling[i] = 0;
                break;
            case NeuroTool.Repair when brain.Damage[i] > 0:
                if (!TryComp<SurgeryNeuroGelComponent>(tool, out var gel) || gel.Uses <= 0)
                    return "neuro-gel-empty";
                brain.Damage[i]--;
                if (--gel.Uses == 0)
                    QueueDel(tool);
                break;
            default:
                return "neuro-missed";
        }
        _neurology.Refresh(uid, head, brain);
        return line;
    }
}
