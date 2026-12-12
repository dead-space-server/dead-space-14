// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Doors.Components;
using Content.Shared.Popups;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.GameStates;
using Robust.Shared.Physics.Events;
using Robust.Shared.Timing;

namespace Content.Shared.DeadSpace.Vampire;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class VampireCombatComponent : Component
{
    [AutoNetworkedField] public NetEntity Elder;
    [AutoNetworkedField] public float Power = 1f;
    [AutoNetworkedField] public TimeSpan ArmorUntil;
    [AutoNetworkedField] public TimeSpan? FrenzyUntil;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class VampireThrallIconComponent : Component
{
    [AutoNetworkedField] public NetEntity Elder;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class VampireBloodPuddleComponent : Component;

public sealed partial class VampireCombatSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<VampireCombatComponent, DamageModifyEvent>(OnDamage);
        SubscribeLocalEvent<VampireBloodPuddleComponent, PreventCollideEvent>(OnPuddleCollision);
        SubscribeLocalEvent<VampireCombatComponent, ShotAttemptedEvent>(OnShotAttempted);
    }

    private void OnDamage(EntityUid uid, VampireCombatComponent vampire, DamageModifyEvent args)
    {
        var resistance = vampire.ArmorUntil > _timing.CurTime ? 0.55f :
            vampire.FrenzyUntil > _timing.CurTime ? 0.7f : 1f;
        if (resistance == 1f && vampire.Power == 1f)
            return;

        var reduced = new DamageSpecifier();
        foreach (var (type, amount) in args.Damage.DamageDict)
            reduced.DamageDict[type] = amount > 0
                ? amount * resistance / (type == "Holy" ? 1f : vampire.Power)
                : amount;
        args.Damage = reduced;
    }

    private void OnPuddleCollision(Entity<VampireBloodPuddleComponent> puddle, ref PreventCollideEvent args)
    {
        if (HasComp<AirlockComponent>(args.OtherEntity))
            args.Cancelled = true;
    }

    private void OnShotAttempted(Entity<VampireCombatComponent> vampire, ref ShotAttemptedEvent args)
    {
        if (args.Cancelled || vampire.Owner != args.User)
            return;

        args.Cancel();
        _popup.PopupClient(Loc.GetString("vampire-cannot-shoot"), args.Used, vampire);
    }
}
