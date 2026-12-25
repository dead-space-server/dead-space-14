// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Damage.Systems;
using Content.Shared.Trigger;
using Content.Shared.Trigger.Systems;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Lavaland;

/// <summary>Gibtonite already counting down goes off at once when it is struck again.</summary>
[RegisterComponent]
public sealed partial class LavalandGibtoniteComponent : Component
{
    /// <summary>The blow that set it off may land as several hits (a burst, a blast): those do not count.</summary>
    [DataField]
    public TimeSpan Grace = TimeSpan.FromSeconds(0.3);

    [ViewVariables]
    public TimeSpan? PrimedAt;
}

public sealed partial class LavalandGibtoniteSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private TriggerSystem _trigger = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LavalandGibtoniteComponent, ActiveTimerTriggerEvent>(OnPrimed);
        SubscribeLocalEvent<LavalandGibtoniteComponent, DamageChangedEvent>(OnDamaged);
    }

    private void OnPrimed(Entity<LavalandGibtoniteComponent> ent, ref ActiveTimerTriggerEvent args)
    {
        ent.Comp.PrimedAt = _timing.CurTime;
    }

    private void OnDamaged(Entity<LavalandGibtoniteComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased || ent.Comp.PrimedAt is not { } primed || _timing.CurTime < primed + ent.Comp.Grace)
            return;

        ent.Comp.PrimedAt = null;
        _trigger.Trigger(ent, args.Origin, "timer");
    }
}
