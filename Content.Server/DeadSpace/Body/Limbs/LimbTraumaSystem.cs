// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DeadSpace.Body;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.Stunnable;

namespace Content.Server.DeadSpace.Body.Limbs;

public sealed partial class LimbTraumaSystem : EntitySystem
{
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private LimbHearingSystem _hearing = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LimbBodyComponent, LimbConcussionEvent>(OnConcussion);
    }

    private void OnConcussion(Entity<LimbBodyComponent> ent, ref LimbConcussionEvent args)
    {
        var time = TimeSpan.FromSeconds(args.Heavy ? 8 : 4);
        _stun.TryAddParalyzeDuration(ent, time);
        _hearing.Damage(ent, args.Heavy ? LimbHearing.ConcussionHeavy : LimbHearing.ConcussionLight, ent.Comp);
    }
}
