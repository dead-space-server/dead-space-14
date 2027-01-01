// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Lavaland.Bosses;
using Content.Shared.DeadSpace.TheCircle.Mor;
using Robust.Shared.Map;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.TheCircle.Mor;

/// <summary>Spawns the particles of the Mor's leap and charge on this client only.</summary>
public sealed partial class MorParticlesSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<MorParticlesEvent>(OnParticles);
    }

    private void OnParticles(MorParticlesEvent args)
    {
        var coords = GetCoordinates(args.Coordinates);
        if (!coords.IsValid(EntityManager))
            return;

        var place = _transform.ToMapCoordinates(coords);
        if (place.MapId == MapId.Nullspace)
            return;

        for (var i = 0; i < args.Count; i++)
        {
            var particle = Spawn(args.Particle, place);
            var motion = EnsureComp<LavalandSpriteMotionComponent>(particle);
            motion.Start = _timing.CurTime;
            motion.Duration = _random.NextFloat(0.5f, 0.9f);
            motion.From = _random.NextVector2(0.25f);
            motion.To = motion.From + _random.NextAngle().ToVec() * _random.NextFloat(0.4f, 1f) * args.Spread;
            motion.Arc = _random.NextFloat(0f, 0.3f);
            motion.Spin = _random.NextFloat(-6f, 6f);
            motion.FadeOut = true;
        }
    }
}
