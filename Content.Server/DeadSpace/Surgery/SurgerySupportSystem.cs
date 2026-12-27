// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Server.Power.EntitySystems;
using Content.Shared.Atmos;
using Content.Shared.Buckle.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.Components;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Power;
using Content.Shared.PowerCell;
using Content.Shared.Verbs;

namespace Content.Server.DeadSpace.Surgery;

[RegisterComponent]
public sealed partial class SurgerySupportUnitComponent : Component
{
    [DataField(required: true)] public LimbOrganMask Organ;
    [DataField] public float CellPerSecond;
    public bool Portable => CellPerSecond > 0;
    public EntityUid? Patient;
    public EntityUid? Line;
    public EntityUid? Holder;
    public bool OxygenWarning;
}

[RegisterComponent]
public sealed partial class SurgerySupportLineComponent : Component
{
    public EntityUid? Unit;
}

public sealed partial class SurgerySupportSystem : EntitySystem
{
    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private PowerCellSystem _cells = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private LimbWoundSystem _limbs = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private RespiratorSystem _breathing = default!;
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    private float _elapsed;
    private float _check;

    public override void Initialize()
    {
        base.Initialize();
        InitializeSupplies();
        SubscribeLocalEvent<SurgerySupportComponent, InhaleLocationEvent>(OnInhale, before: [typeof(InternalsSystem)]);
        SubscribeLocalEvent<SurgerySupportUnitComponent, AnchorStateChangedEvent>(OnAnchor);
        SubscribeLocalEvent<SurgerySupportUnitComponent, PowerCellChangedEvent>(OnCellChanged);
        SubscribeLocalEvent<SurgerySupportUnitComponent, GetVerbsEvent<AlternativeVerb>>(OnVerbs);
        SubscribeLocalEvent<SurgerySupportUnitComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<SurgerySupportUnitComponent, PowerChangedEvent>(OnPower);
        SubscribeLocalEvent<SurgerySupportUnitComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<SurgerySupportComponent, UnbuckledEvent>(OnLeave);
        SubscribeLocalEvent<SurgerySupportUnitComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<SurgerySupportLineComponent, AfterInteractEvent>(OnUseLine);
        SubscribeLocalEvent<SurgerySupportLineComponent, DroppedEvent>(OnDrop);
        SubscribeLocalEvent<SurgerySupportLineComponent, GotEquippedEvent>(OnWear);
        SubscribeLocalEvent<SurgerySupportLineComponent, GotUnequippedEvent>(OnRemove);
        SubscribeLocalEvent<SurgerySupportLineComponent, ComponentShutdown>(OnLineGone);
    }

    private void OnLeave(Entity<SurgerySupportComponent> ent, ref UnbuckledEvent args)
    {
        var query = EntityQueryEnumerator<SurgerySupportUnitComponent>();
        while (query.MoveNext(out var uid, out var unit))
        {
            if (unit.Patient == ent.Owner && !unit.Portable)
                Disconnect((uid, unit));
        }
    }

    private void OnInhale(Entity<SurgerySupportComponent> ent, ref InhaleLocationEvent args)
    {
        if (ent.Comp.Ventilator is not { } uid || !TryComp<SurgerySupportUnitComponent>(uid, out var unit)
            || unit.Patient != ent.Owner || !TryGas((uid, unit), ent.Owner, out var source, out _))
            return;

        args.ExternallyVentilated = true;
        args.Gas = source.Comp.Air;
    }

    private bool Powered(Entity<SurgerySupportUnitComponent> unit)
    {
        return unit.Comp.Portable
            ? _cells.HasCharge(unit.Owner, unit.Comp.CellPerSecond)
            : Transform(unit).Anchored && _power.IsPowered(unit);
    }

    private void OnCellChanged(Entity<SurgerySupportUnitComponent> ent, ref PowerCellChangedEvent args)
    {
        if (args.Ejected)
            Disconnect(ent);
        else
            RefreshDisplay(ent);
    }

    private void OnAnchor(Entity<SurgerySupportUnitComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (!ent.Comp.Portable && !args.Anchored)
            Disconnect(ent);
        else
            RefreshDisplay(ent);
    }

    private void OnPower(Entity<SurgerySupportUnitComponent> ent, ref PowerChangedEvent args)
    {
        if (!args.Powered)
            Disconnect(ent);
        else
            RefreshDisplay(ent);
    }

    private void OnShutdown(Entity<SurgerySupportUnitComponent> ent, ref ComponentShutdown args)
    {
        Disconnect(ent);
    }

    private void OnExamine(Entity<SurgerySupportUnitComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(ent.Comp.Patient is { } patient && Exists(patient)
            ? Loc.GetString("ds-support-running", ("name", Name(patient)))
            : Loc.GetString("ds-support-idle"));
        ExamineSupplies(ent, ref args);
    }

    private void OnVerbs(Entity<SurgerySupportUnitComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || ent.Comp.Portable)
            return;

        if (ent.Comp.Patient != null)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("ds-support-disconnect"),
                Act = () => Disconnect(ent),
            });
            return;
        }

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString(ent.Comp.Line == null ? "ds-support-take" : "ds-support-retract"),
            Act = () => ToggleLine(ent, user),
        });
    }

    private void OnActivate(Entity<SurgerySupportUnitComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        args.Handled = true;
        ToggleLine(ent, args.User);
    }

    internal void ToggleLine(Entity<SurgerySupportUnitComponent> unit, EntityUid user)
    {
        if (!_interaction.InRangeUnobstructed(user, unit.Owner))
            return;

        if (unit.Comp.Patient != null || unit.Comp.Line != null)
        {
            Disconnect(unit);
            return;
        }

        if (!Powered(unit))
        {
            _popup.PopupEntity(Loc.GetString(unit.Comp.Portable ? "ds-support-no-cell" : "ds-support-no-power"), unit, user);
            return;
        }

        if (unit.Comp.Organ == LimbOrganMask.Kidneys && DialysisIssue(unit) is { } issue)
        {
            _popup.PopupEntity(Loc.GetString(issue), unit, user);
            return;
        }

        var mask = unit.Comp.Organ == LimbOrganMask.Lungs;
        if (mask && !TryGas(unit, null, out _, out _))
        {
            _popup.PopupEntity(Loc.GetString("ds-support-vent-tank"), unit, user);
            return;
        }

        var line = SpawnAtPosition(mask ? "SurgerySupportMask" : "SurgerySupportNeedle", Transform(user).Coordinates);
        if (!_hands.TryGetEmptyHand(user, out var slot) || !_hands.TryPickup(user, line, slot))
        {
            QueueDel(line);
            _popup.PopupEntity(Loc.GetString("iv-drip-needle-no-hand"), unit, user);
            return;
        }

        Comp<SurgerySupportLineComponent>(line).Unit = unit.Owner;
        unit.Comp.Line = line;
        unit.Comp.Holder = user;
        Hose(unit, user, false, _hands.TryGetHand(user, slot, out var hand) ? hand.Value.Location : HandLocation.Middle);
    }

    private void Hose(Entity<SurgerySupportUnitComponent> unit, EntityUid target, bool connected, HandLocation hand = HandLocation.Middle)
    {
        var hose = EnsureComp<SurgerySupportHoseComponent>(unit);
        hose.Target = target;
        hose.Organ = unit.Comp.Organ;
        hose.Connected = connected;
        hose.Portable = unit.Comp.Portable;
        hose.Hand = hand;
        Dirty(unit.Owner, hose);
    }

    private void OnUseLine(Entity<SurgerySupportLineComponent> line, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target || !HasComp<LimbBodyComponent>(target))
            return;

        args.Handled = true;
        AttachLine(line, args.User, target);
    }

    internal bool AttachLine(Entity<SurgerySupportLineComponent> line, EntityUid user, EntityUid target)
    {
        if (line.Comp.Unit is not { } uid || !TryComp<SurgerySupportUnitComponent>(uid, out var unit)
            || unit.Line != line.Owner || unit.Holder != user || !_hands.IsHolding(user, line.Owner))
        {
            _popup.PopupEntity(Loc.GetString("ds-support-line-lost"), target, user);
            return false;
        }

        if (!_interaction.InRangeUnobstructed(user, target))
        {
            _popup.PopupEntity(Loc.GetString("ds-support-patient-reach"), target, user);
            return false;
        }

        if (!_interaction.InRangeUnobstructed(user, uid, range: 2.5f))
        {
            _popup.PopupEntity(Loc.GetString("ds-support-holder-reach"), target, user);
            return false;
        }

        if (unit.Organ != LimbOrganMask.Lungs)
            return Connect((uid, unit), target, user);

        if (!CanConnect((uid, unit), target, user) || !CheckGas((uid, unit), target, user))
            return false;

        if (!_inventory.TryGetSlotEntity(target, "mask", out _)
            && _inventory.TryEquip(user, target, line.Owner, "mask", silent: true)
            && unit.Patient == target)
            return true;

        _popup.PopupEntity(Loc.GetString("ds-support-mask-blocked"), target, user);
        return false;
    }

    private void OnWear(Entity<SurgerySupportLineComponent> line, ref GotEquippedEvent args)
    {
        if (line.Comp.Unit is not { } uid || !TryComp<SurgerySupportUnitComponent>(uid, out var unit))
            return;

        if (args.Slot != "mask" || unit.Organ != LimbOrganMask.Lungs || unit.Line != line.Owner
            || !Connect((uid, unit), args.Equipee, unit.Holder ?? args.Equipee))
            Disconnect((uid, unit));
    }

    private void OnRemove(Entity<SurgerySupportLineComponent> line, ref GotUnequippedEvent args) => ReturnLine(line);
    private void OnDrop(Entity<SurgerySupportLineComponent> line, ref DroppedEvent args) => ReturnLine(line);
    private void OnLineGone(Entity<SurgerySupportLineComponent> line, ref ComponentShutdown args) => ReturnLine(line);

    private void ReturnLine(Entity<SurgerySupportLineComponent> line)
    {
        if (line.Comp.Unit is { } uid && TryComp<SurgerySupportUnitComponent>(uid, out var unit) && unit.Line == line.Owner)
            Disconnect((uid, unit));
    }

    private void ClearLine(SurgerySupportUnitComponent unit)
    {
        var line = unit.Line;
        unit.Line = null;
        unit.Holder = null;
        if (line is { } uid && !TerminatingOrDeleted(uid))
            QueueDel(uid);
    }

    private bool Already(EntityUid patient, LimbOrganMask organ)
    {
        return TryComp<SurgerySupportComponent>(patient, out var support) && (support.Connected & organ) != 0;
    }

    internal string? PatientIssue(Entity<SurgerySupportUnitComponent> unit, EntityUid patient)
    {
        if (TerminatingOrDeleted(patient) || !TryComp<LimbBodyComponent>(patient, out var limbs))
            return "ds-support-incompatible";
        if (_mobs.IsDead(patient))
            return "ds-support-patient-dead";
        if (!limbs.Bleeds || (limbs.Present & unit.Comp.Organ) == 0)
            return "ds-support-incompatible";

        if (unit.Comp.Organ == LimbOrganMask.Lungs && (int) LimbOrgan.Lungs < limbs.Organs.Count
            && limbs.Organs[(int) LimbOrgan.Lungs].Missing)
            return "ds-support-lungs-missing";

        if (unit.Comp.Organ != LimbOrganMask.Heart)
            return _interaction.InRangeUnobstructed(unit.Owner, patient, range: 2.5f)
                ? null : "ds-support-patient-range";

        if (!TryComp<BuckleComponent>(patient, out var buckle) || buckle.BuckledTo is not { } table
            || !HasComp<SurgeryXrayTableComponent>(table))
            return "ds-support-table-required";

        return _interaction.InRangeUnobstructed(unit.Owner, table, range: 1.65f)
            ? null : "ds-support-table-range";
    }

    private bool CanConnect(Entity<SurgerySupportUnitComponent> unit, EntityUid patient, EntityUid user)
    {
        string issue;
        if (unit.Comp.Patient != null)
            issue = "ds-support-busy";
        else if (Already(patient, unit.Comp.Organ))
            issue = "ds-support-already-connected";
        else if (!Powered(unit))
            issue = unit.Comp.Portable ? "ds-support-no-cell" : "ds-support-no-power";
        else if (PatientIssue(unit, patient) is { } reason)
            issue = reason;
        else
            return true;

        _popup.PopupEntity(Loc.GetString(issue, ("device", Name(unit))), patient, user);
        return false;
    }

    private bool Connect(Entity<SurgerySupportUnitComponent> unit, EntityUid patient, EntityUid user)
    {
        if (!CanConnect(unit, patient, user) || !PrepareSupplies(unit, patient, user))
            return false;

        if (unit.Comp.Organ != LimbOrganMask.Lungs)
            ClearLine(unit.Comp);
        unit.Comp.Holder = null;
        Hose(unit, patient, true);
        unit.Comp.Patient = patient;
        var support = EnsureComp<SurgerySupportComponent>(patient);
        support.Connected |= unit.Comp.Organ;
        if (unit.Comp.Organ == LimbOrganMask.Lungs)
            support.Ventilator = unit.Owner;
        if (unit.Comp.Organ == LimbOrganMask.Heart)
            UpdateOxygenator(unit, patient, support, false);
        RefreshDisplay(unit);
        _popup.PopupEntity(Loc.GetString("ds-support-start", ("device", Name(unit))), patient);
        return true;
    }

    public void Disconnect(Entity<SurgerySupportUnitComponent> unit)
    {
        ClearLine(unit.Comp);
        if (!TerminatingOrDeleted(unit.Owner))
            RemComp<SurgerySupportHoseComponent>(unit.Owner);
        var previous = unit.Comp.Patient;
        unit.Comp.Patient = null;
        unit.Comp.OxygenWarning = false;
        if (!TerminatingOrDeleted(unit.Owner))
            RefreshDisplay(unit);
        if (previous is not { } patient || TerminatingOrDeleted(patient) || !TryComp<SurgerySupportComponent>(patient, out var support))
            return;

        support.Connected &= ~unit.Comp.Organ;
        if (unit.Comp.Organ == LimbOrganMask.Lungs)
            support.Ventilator = null;
        if (unit.Comp.Organ == LimbOrganMask.Heart)
            support.Oxygenated = false;
        if (support.Supported == LimbOrganMask.None)
            RemComp<SurgerySupportComponent>(patient);

        _popup.PopupEntity(Loc.GetString("ds-support-stop", ("device", Name(unit))), patient);
        _limbs.RecheckLife(patient);
    }

    public override void Update(float frameTime)
    {
        _elapsed += frameTime;
        _check += frameTime;
        if (_check < 0.25f)
            return;

        _check %= 0.25f;
        var tick = _elapsed >= 1f;
        if (tick)
            _elapsed %= 1f;

        var query = EntityQueryEnumerator<SurgerySupportUnitComponent>();
        while (query.MoveNext(out var uid, out var unit))
        {
            if (tick && unit.Patient == null)
                RefreshDisplay((uid, unit));

            if (unit.Holder is { } holder)
            {
                if (unit.Line is not { } line || !Exists(holder) || !_hands.IsHolding(holder, line)
                    || !Powered((uid, unit))
                    || !_interaction.InRangeUnobstructed(uid, holder, range: 2.5f))
                    Disconnect((uid, unit));
                continue;
            }

            if (unit.Patient is not { } patient)
                continue;

            if (!Powered((uid, unit)) || PatientIssue((uid, unit), patient) != null)
            {
                Disconnect((uid, unit));
                continue;
            }

            Service((uid, unit), patient, tick);
        }
    }

    internal void Service(Entity<SurgerySupportUnitComponent> unit, EntityUid patient, bool tick)
    {
        if (unit.Comp.Patient != patient || !TryComp<SurgerySupportComponent>(patient, out var support))
            return;

        switch (unit.Comp.Organ)
        {
            case LimbOrganMask.Heart:
                UpdateOxygenator(unit, patient, support, tick);
                break;
            case LimbOrganMask.Lungs:
                RunVentilator(unit, patient, tick);
                break;
            case LimbOrganMask.Kidneys:
                Dialyze(unit, patient, tick);
                break;
        }

        if (tick && unit.Comp.Patient != null)
            RefreshDisplay(unit);
    }

    private void Ventilate(EntityUid patient, GasMixture breath, bool bypass)
    {
        if (!TryComp<RespiratorComponent>(patient, out var respirator))
            return;

        if (bypass)
            _breathing.UpdateSaturation(patient, 2f, respirator);
        else
        {
            _breathing.Exhale((patient, respirator));
            breath.Volume = respirator.BreathVolume;
            if (!_breathing.InhaleGas((patient, respirator), breath))
                return;
        }

        Heal(patient, "Asphyxiation", _mobs.IsCritical(patient) ? 2f : 1f);
    }

    private void Heal(EntityUid patient, string type, float amount)
    {
        if (!TryComp<DamageableComponent>(patient, out var damage)
            || !damage.Damage.DamageDict.TryGetValue(type, out var current) || current <= 0)
            return;

        var healing = new DamageSpecifier();
        healing.DamageDict[type] = -FixedPoint2.New(amount);
        _damage.TryChangeDamage(patient, healing, true, false);
    }
}
