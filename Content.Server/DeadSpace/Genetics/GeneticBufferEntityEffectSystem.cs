// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Genetics;
using Content.Shared.EntityEffects;
using Content.Shared.Mobs.Components;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticBufferEntityEffectSystem : EntityEffectSystem<MobStateComponent, GeneticBuffer>
{
    [Dependency] private GeneticsSystem _genetics = default!;

    protected override void Effect(Entity<MobStateComponent> entity, ref EntityEffectEvent<GeneticBuffer> args)
    {
        _genetics.ApplyGeneticBuffer(entity);
    }
}

public sealed partial class GeneticStabilizerEntityEffectSystem : EntityEffectSystem<GenomeComponent, GeneticStabilizer>
{
    [Dependency] private GeneticsSystem _genetics = default!;

    protected override void Effect(Entity<GenomeComponent> entity, ref EntityEffectEvent<GeneticStabilizer> args)
    {
        entity.Comp.Strain = Math.Max(0, entity.Comp.Strain - 2);
        _genetics.EaseWithdrawal(entity.Owner, false);
    }
}
