// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Atmos.EntitySystems;
using Content.Server.DeadSpace.Attachments;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Server.DeadSpace.Lavaland.SecretBoss;
using Content.Shared.Damage.Components;
using Content.Shared.DeadSpace.Lavaland;
using Content.Shared.DeadSpace.Attachments;
using Content.Shared.DeadSpace.Lavaland.Components;
using Content.Shared.Examine;
using Content.Shared.Movement.Systems;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Upgrades;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Lavaland;

/// <summary>Weakens kinetic weapons outside of lavaland-like pressure. See <see cref="LavalandPressureDamageComponent"/>.</summary>
public sealed partial class LavalandPressureDamageSystem : SharedLavalandPressureDamageSystem
{
    [Dependency] private AtmosphereSystem _atmos = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedMeleeWeaponSystem _melee = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LavalandPressureDamageComponent, ExaminedEvent>(OnExamined);
        // After the upgrades have added their damage: it is weakened too.
        SubscribeLocalEvent<LavalandPressureDamageComponent, AmmoShotEvent>(OnAmmoShot,
            after: new[] { typeof(GunUpgradeSystem) });
        SubscribeLocalEvent<LavalandPressureDamageComponent, DamageMarkerDetonatedEvent>(OnMarkDetonated,
            after: new[] { typeof(AttachmentSystem) });
    }

    /// <summary>How often a weapon's air is looked at, so its holder's client knows how hard it hits.</summary>
    private static readonly TimeSpan PressureCheckInterval = TimeSpan.FromSeconds(0.5);

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<LavalandPressureDamageComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (now < comp.NextPressureCheck)
                continue;

            comp.NextPressureCheck = now + PressureCheckInterval;
            RefreshWeakened((uid, comp));
        }
    }

    protected override void RefreshWeakened(Entity<LavalandPressureDamageComponent> ent)
    {
        var weakened = IsWeakened(ent);
        if (ent.Comp.Weakened == weakened)
            return;

        ent.Comp.Weakened = weakened;
        Dirty(ent);

        // Worn: the wearer's speed changes with it. Refresh skips a parent that cannot move.
        if (ent.Comp.WalkModifier != 1f || ent.Comp.SprintModifier != 1f)
            _movement.RefreshMovementSpeedModifiers(Transform(ent).ParentUid);
    }

    /// <summary>True if the weapon is outside of the pressure range and should be weakened.</summary>
    public bool IsWeakened(Entity<LavalandPressureDamageComponent> ent)
    {
        var xform = Transform(ent);

        // Places fought with lavaland gear under breathable air (the Celestial zone).
        if (xform.MapUid is { } map && HasComp<LavalandKineticZoneComponent>(map))
            return false;

        var pressure = _atmos.GetTileMixture((ent.Owner, xform))?.Pressure ?? 0f;
        return pressure < ent.Comp.LowerBound || pressure > ent.Comp.UpperBound;
    }

    /// <summary>Every projectile of the shot: the gun shot event only knows the first pellet of a spread.</summary>
    private void OnAmmoShot(Entity<LavalandPressureDamageComponent> ent, ref AmmoShotEvent args)
    {
        if (!ent.Comp.ApplyToProjectiles || !IsWeakened(ent))
            return;

        foreach (var ammo in args.FiredProjectiles)
        {
            if (TryComp<ProjectileComponent>(ammo, out var projectile))
                projectile.Damage *= ent.Comp.OutOfRangeModifier;
            if (TryComp<StaminaDamageOnCollideComponent>(ammo, out var stamina))
                stamina.Damage *= ent.Comp.OutOfRangeModifier;
        }
    }

    /// <summary>The mark, like any hit, is weaker off lavaland; on a boss it also adds the weapon's blow, weakened the same way.</summary>
    private void OnMarkDetonated(Entity<LavalandPressureDamageComponent> ent, ref DamageMarkerDetonatedEvent args)
    {
        if (ent.Comp.ApplyToMelee && IsWeakened(ent))
            args.BonusDamage *= ent.Comp.OutOfRangeModifier;

        var modifier = BossMarkModifier(ent.Comp, args.Target);
        if (modifier > 0f)
            args.BonusDamage += _melee.GetDamage(ent, args.User) * modifier;
    }

    private float BossMarkModifier(LavalandPressureDamageComponent comp, EntityUid target)
    {
        if (HasComp<LavalandMadMinerComponent>(target) || HasComp<LavalandEliteComponent>(target) ||
            HasComp<LavalandLegionMegafaunaComponent>(target))
        {
            return comp.MinibossMarkModifier;
        }

        // The Celestial is no arena boss, but the mark hurts it all the same.
        return HasComp<LavalandBossComponent>(target) || HasComp<LavalandSecretBossMobComponent>(target) ||
               TryComp<LavalandAshWolfComponent>(target, out var wolf) && !wolf.Tamed
            ? comp.BossMarkModifier
            : 0f;
    }

    private void OnExamined(Entity<LavalandPressureDamageComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString(ent.Comp.ExamineText,
            ("min", Math.Round(ent.Comp.LowerBound)),
            ("max", Math.Round(ent.Comp.UpperBound)),
            ("percent", Math.Round(ent.Comp.OutOfRangeModifier * 100))));
    }
}
