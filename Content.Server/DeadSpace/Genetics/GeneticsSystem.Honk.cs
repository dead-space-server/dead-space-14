// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DeadSpace.Slippery;
using Content.Shared.Mobs.Components;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    private static readonly SoundSpecifier GeneHorn = new SoundCollectionSpecifier("BikeHorn");
    private static readonly EntProtoId GenePeel = "GeneticsBananaPeel";
    [Dependency] private SharedAudioSystem _geneticAudio = default!;

    private void OnHonk(Entity<GenomeComponent> ent, ref GeneticHonkActionEvent args)
    {
        if (!TryGetAbility(ent, args, out var strain))
            return;

        var amplified = ent.Comp.Phenotypes.Contains("GeneticsHonkResonator");
        _geneticAudio.PlayPvs(GeneHorn, ent.Owner, AudioParams.Default.WithMaxDistance(amplified ? 12 : 7));
        if (amplified && !_containers.IsEntityInContainer(ent.Owner))
        {
            const float radius = 1.8f;
            var position = _transform.GetMapCoordinates(ent.Owner);
            foreach (var target in _geneAuraLookup.GetEntitiesInRange<MobStateComponent>(position, radius))
            {
                if (target.Owner == ent.Owner || !_mobs.IsAlive(target.Owner, target.Comp) ||
                    _containers.IsEntityInContainer(target.Owner) ||
                    !_geneAuraInteraction.InRangeUnobstructed(ent.Owner, target.Owner, radius))
                    continue;

                _stamina.TakeStaminaDamage(target.Owner, 12, source: ent.Owner);
            }
        }

        ChargeAbility(ent, args, strain + (amplified ? 2 : 0));
    }

    private void OnPeel(Entity<GenomeComponent> ent, ref GeneticPeelActionEvent args)
    {
        if (!TryGetAbility(ent, args, out var strain) || _containers.IsEntityInContainer(ent.Owner))
            return;

        Spawn(GenePeel, _transform.GetMapCoordinates(ent.Owner));
        if (ent.Comp.Phenotypes.Contains("GeneticsHonkGland"))
            _geneticAudio.PlayPvs(GeneHorn, ent.Owner);

        ChargeAbility(ent, args, strain);
    }

    private void OnHonkSlip(Entity<GenomeComponent> ent, ref SlippedEvent args)
    {
        TryReflexHonk(ent);
    }

    private void TryReflexHonk(Entity<GenomeComponent> ent)
    {
        if (!ent.Comp.Phenotypes.Contains("GeneticsHonkReflex") || !_mobs.IsAlive(ent.Owner) ||
            ent.Comp.NextReflexHonk > _timing.CurTime)
            return;

        ent.Comp.NextReflexHonk = _timing.CurTime + TimeSpan.FromSeconds(4);
        _geneticAudio.PlayPvs(GeneHorn, ent.Owner);
    }
}
