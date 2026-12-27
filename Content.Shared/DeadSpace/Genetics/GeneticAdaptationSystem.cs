// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Atmos;
using Content.Shared.Inventory;
using Content.Shared.Slippery;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Damage.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Genetics;

[RegisterComponent, NetworkedComponent]
public sealed partial class GeneticHulkComponent : Component;

[RegisterComponent, NetworkedComponent]
public sealed partial class GeneticMyofibrilComponent : Component;

[RegisterComponent]
public sealed partial class GeneticVacuumAdaptationComponent : Component;

[RegisterComponent, NetworkedComponent]
public sealed partial class GeneticAdhesionComponent : Component;

public sealed partial class GeneticAdaptationSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private IComponentFactory _factory = default!;

    private static readonly EntProtoId SharpEyeReference = "WeaponSniperHristov";

    public T? GetSharpEyeScope<T>() where T : SharedEyeCursorOffsetComponent, new()
    {
        return _prototypes.Index(SharpEyeReference).TryComp<T>(out var scope, _factory) ? scope : null;
    }

    public override void Initialize()
    {
        SubscribeLocalEvent<GeneticHulkComponent, GetMeleeDamageEvent>(OnHulkPunch);
        SubscribeLocalEvent<GeneticMyofibrilComponent, GetMeleeDamageEvent>(OnMyofibrilPunch);
        SubscribeLocalEvent<GeneticAdhesionComponent, SlipAttemptEvent>(OnBarefootSlip);
        SubscribeLocalEvent<GeneticVacuumAdaptationComponent, DamageModifyEvent>(OnVacuumCold);
        SubscribeLocalEvent<GeneticVacuumAdaptationComponent, RefreshPressureImmunityEvent>(OnVacuumPressure);
    }

    public bool CanUseSharpEye(EntityUid item)
    {
        if (!HasComp<GunComponent>(item) || HasComp<PacifismAllowedGunComponent>(item) ||
            HasComp<CursorOffsetRequiresWieldComponent>(item) || HasComp<CursorOffsetInHandComponent>(item))
            return false;

        if (TryComp<BatteryAmmoProviderComponent>(item, out var battery))
            return _prototypes.Index(battery.Prototype).HasComp<HitscanBasicDamageComponent>(_factory);

        return HasComp<BallisticAmmoProviderComponent>(item) || HasComp<ChamberMagazineAmmoProviderComponent>(item) ||
               HasComp<MagazineAmmoProviderComponent>(item) || HasComp<RevolverAmmoProviderComponent>(item);
    }

    private void OnBarefootSlip(EntityUid uid, GeneticAdhesionComponent component, SlipAttemptEvent args)
    {
        if (!_inventory.TryGetSlotEntity(uid, "shoes", out _))
            args.NoSlip = true;
    }

    private void OnMyofibrilPunch(Entity<GeneticMyofibrilComponent> ent, ref GetMeleeDamageEvent args)
    {
        if (args.User == ent.Owner && args.Weapon == ent.Owner)
            args.Damage.DamageDict["Blunt"] = args.Damage.DamageDict.GetValueOrDefault("Blunt") + 9;
    }

    private void OnHulkPunch(Entity<GeneticHulkComponent> ent, ref GetMeleeDamageEvent args)
    {
        if (args.User == ent.Owner && args.Weapon == ent.Owner)
            args.Damage.DamageDict["Blunt"] = args.Damage.DamageDict.GetValueOrDefault("Blunt") + 24;
    }

    private void OnVacuumCold(Entity<GeneticVacuumAdaptationComponent> ent, ref DamageModifyEvent args)
    {
        if (args.Damage.DamageDict.TryGetValue("Cold", out var amount) && amount > 0)
            args.Damage.DamageDict["Cold"] = amount * 0.4f;
    }

    private void OnVacuumPressure(Entity<GeneticVacuumAdaptationComponent> ent, ref RefreshPressureImmunityEvent args)
    {
        args.IsImmune = true;
    }
}
