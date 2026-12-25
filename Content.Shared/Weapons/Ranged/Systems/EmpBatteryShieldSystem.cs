using Content.Shared.Emp;
using Content.Shared.Popups;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Timing;

namespace Content.Shared.Weapons.Ranged.Systems;

public sealed partial class EmpBatteryShieldSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EmpBatteryShieldComponent, EmpPulseEvent>(OnEmpPulse);
        SubscribeLocalEvent<EmpBatteryShieldComponent, ShotAttemptedEvent>(OnShotAttempted);
    }

    private void OnEmpPulse(Entity<EmpBatteryShieldComponent> ent, ref EmpPulseEvent args)
    {
        args.Affected = true;
        args.Disabled = true;
        args.Duration = ent.Comp.DisableDuration;
    }

    private void OnShotAttempted(Entity<EmpBatteryShieldComponent> ent, ref ShotAttemptedEvent args)
    {
        if (!HasComp<EmpDisabledComponent>(ent.Owner))
            return;

        args.Cancel();

        // Raised every tick while the trigger is held.
        if (_timing.CurTime < ent.Comp.NextPopup)
            return;

        ent.Comp.NextPopup = _timing.CurTime + ent.Comp.PopupCooldown;
        _popup.PopupClient(Loc.GetString("emp-battery-shield-disabled", ("item", ent.Owner)), ent.Owner, args.User);
    }
}
