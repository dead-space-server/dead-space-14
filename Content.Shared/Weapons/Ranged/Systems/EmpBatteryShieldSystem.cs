using Content.Shared.Emp;
using Content.Shared.Weapons.Ranged.Events;

namespace Content.Shared.Weapons.Ranged.Systems;

public sealed class EmpBatteryShieldSystem : EntitySystem
{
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
        if (HasComp<EmpDisabledComponent>(ent.Owner))
            args.Cancel();
    }
}
