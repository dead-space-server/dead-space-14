// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DeadSpace.Lavaland.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Attachments;
using Content.Shared.Mobs.Systems;

namespace Content.Server.DeadSpace.Lavaland;

/// <summary>See <see cref="LavalandMarkerRewardComponent"/>.</summary>
public sealed partial class LavalandMarkerRewardSystem : EntitySystem
{
    [Dependency] private BloodstreamSystem _bloodstream = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MobStateSystem _mobState = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LavalandMarkerRewardComponent, DamageMarkerDetonatedEvent>(OnDetonated);
    }

    private void OnDetonated(Entity<LavalandMarkerRewardComponent> ent, ref DamageMarkerDetonatedEvent args)
    {
        // A mark on a corpse gives nothing.
        if (_mobState.IsDead(args.Target))
            return;

        if (ent.Comp.Heal > 0)
            _damageable.HealEvenly(args.User, -ent.Comp.Heal, origin: ent);

        if (ent.Comp.Reagents.Count == 0)
            return;

        var solution = new Solution();
        foreach (var (reagent, quantity) in ent.Comp.Reagents)
        {
            solution.AddReagent(reagent, quantity);
        }

        _bloodstream.TryAddToBloodstream(args.User, solution);
    }
}
