// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Anomaly;
using Content.Shared.Anomaly.Components;
using Content.Shared.DeadSpace.Dominator;
using Content.Shared.Examine;
using Content.Shared.Lock;
using Content.Shared.Singularity.Components;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Anomaly;

/// <summary>Набор комбинации частиц на М.А.К.А.К. и М.А.Р.Т.Ы.Х.</summary>
public sealed partial class ParticleComboSystem : EntitySystem
{
    [Dependency] private BatteryWeaponFireModesSystem _fireModes = default!;
    [Dependency] private DominatorSystem _dominator = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        Subs.BuiEvents<ParticleComboComponent>(ParticleComboUiKey.Key,
            subs =>
            {
                subs.Event<ParticleComboAddMessage>(OnAdd);
                subs.Event<ParticleComboResetMessage>(OnReset);
            });
        SubscribeLocalEvent<ParticleComboComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<ParticleComboComponent, AttemptShootEvent>(OnAttemptShoot);
        SubscribeLocalEvent<ParticleComboComponent, ExaminedEvent>(OnExamined);
    }

    private void OnState(Entity<ParticleComboComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateUi(ent);
    }

    private void OnAttemptShoot(Entity<ParticleComboComponent> ent, ref AttemptShootEvent args)
    {
        if (args.Cancelled || ent.Comp.Complete)
            return;

        args.Cancelled = true;
        args.Message = Loc.GetString("particle-combo-incomplete");
    }

    private void OnExamined(Entity<ParticleComboComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(ent.Comp.Slots.Count == 0
            ? Loc.GetString("particle-combo-examine-empty")
            : Loc.GetString("particle-combo-examine", ("combo", AnomalyParticles.GetName(ent.Comp.Slots))));
    }

    private void OnAdd(Entity<ParticleComboComponent> ent, ref ParticleComboAddMessage args)
    {
        if (IsLocked(ent) || !Enum.IsDefined(args.Particle))
            return;

        // Омега есть только у модернизированного оружия и ни с чем не смешивается.
        if (args.Particle == AnomalyParticle.Omega && !HasOmega(ent))
            return;

        AnomalyParticles.Add(ent.Comp.Slots, args.Particle);
        if (ent.Comp.Complete && !TryApply(ent, args.Actor))
            ent.Comp.Slots.Clear();

        Dirty(ent);
        UpdateUi(ent);
    }

    private void OnReset(Entity<ParticleComboComponent> ent, ref ParticleComboResetMessage args)
    {
        if (IsLocked(ent))
            return;

        ent.Comp.Slots.Clear();
        Dirty(ent);
        UpdateUi(ent);
    }

    private bool IsLocked(EntityUid uid)
    {
        return TryComp<LockComponent>(uid, out var lockComp) && lockComp.Locked;
    }

    private void UpdateUi(EntityUid uid)
    {
        if (_ui.TryGetOpenUi(uid, ParticleComboUiKey.Key, out var bui))
            bui.Update();
    }

    /// <summary>Переключает устройство на снаряд, который соответствует набранной комбинации.</summary>
    private bool TryApply(Entity<ParticleComboComponent> ent, EntityUid user)
    {
        if (!AnomalyParticles.TryGetType(ent.Comp.Slots, out var type))
            return false;

        var projectiles = GetProjectiles(ent);
        var index = projectiles.FindIndex(proto => GetParticleType(proto) == type);
        if (index < 0)
            return false;

        if (TryComp<BatteryWeaponFireModesComponent>(ent, out var modes))
            return _fireModes.TrySetFireMode((ent, modes), index, user);

        if (TryComp<DominatorComponent>(ent, out var dominator))
            return _dominator.TrySetFireMode(ent, dominator, index, user);

        if (!TryComp<EmitterComponent>(ent, out var emitter))
            return false;

        emitter.BoltType = projectiles[index];
        Dirty(ent, emitter);
        return true;
    }

    /// <summary>Снаряды устройства в том же порядке, что и его режимы.</summary>
    private List<EntProtoId> GetProjectiles(EntityUid uid)
    {
        if (TryComp<BatteryWeaponFireModesComponent>(uid, out var modes))
            return modes.FireModes.Select(mode => mode.Prototype).ToList();

        if (TryComp<DominatorComponent>(uid, out var dominator))
            return dominator.FireModes.Select(mode => mode.Prototype).ToList();

        return CompOrNull<EmitterComponent>(uid)?.SelectableTypes ?? new List<EntProtoId>();
    }

    /// <summary>Снаряд сменили сигналом, набранная комбинация должна ему соответствовать.</summary>
    public void SetFromProjectile(Entity<ParticleComboComponent?> ent, EntProtoId projectile)
    {
        if (!Resolve(ent, ref ent.Comp, false) ||
            GetParticleType(projectile) is not { } type ||
            !AnomalyParticles.TryGetCombo(type, out var combo))
        {
            return;
        }

        ent.Comp.Slots = new List<AnomalyParticle>(combo);
        Dirty(ent);
    }

    public bool HasOmega(EntityUid uid)
    {
        return GetProjectiles(uid).Exists(proto => GetParticleType(proto) == AnomalousParticleType.Default);
    }

    private AnomalousParticleType? GetParticleType(EntProtoId projectile)
    {
        return _proto.TryIndex(projectile, out var proto) &&
               proto.TryGetComponent<AnomalousParticleComponent>(out var particle, Factory)
            ? particle.ParticleType
            : null;
    }
}
