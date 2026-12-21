// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Shared.Damage;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Speech;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Genetics;

[RegisterComponent]
public sealed partial class GeneticAuraEmitterComponent : Component
{
    [DataField] public DamageSpecifier Damage = new();
    [DataField] public DamageSpecifier? SelfDamage;
    [DataField] public float Radius = 2f;
    public TimeSpan NextPulse;
}

public sealed partial class GeneticsSystem
{
    [Dependency] private EntityLookupSystem _geneAuraLookup = default!;
    [Dependency] private SharedInteractionSystem _geneAuraInteraction = default!;

    private void OnHulkSpeech(EntityUid uid, GeneticHulkComponent hulk, AccentGetEvent args)
    {
        args.Message = args.Message.ToUpperInvariant();
    }

    private void SyncAuras(EntityUid patient, GenomeComponent genome)
    {
        var desired = new HashSet<EntProtoId>();
        var cancel = genome.Phenotypes.Contains("GeneticsThermalAura") && genome.Phenotypes.Contains("GeneticsCryoAura");
        foreach (var id in genome.Phenotypes)
        {
            if (cancel && id.Id is "GeneticsThermalAura" or "GeneticsCryoAura")
                continue;

            if (_prototypes.TryIndex(id, out var trait) && trait.Aura is { } aura)
                desired.Add(aura);
        }

        foreach (var (aura, emitter) in genome.Auras.ToArray())
        {
            if (desired.Contains(aura) && !TerminatingOrDeleted(emitter))
                continue;

            genome.Auras.Remove(aura);
            QueueDel(emitter);
        }

        foreach (var aura in desired)
        {
            if (!genome.Auras.ContainsKey(aura))
                genome.Auras[aura] = SpawnAttachedTo(aura, new EntityCoordinates(patient, Vector2.Zero));
        }
    }

    internal void PulseAuras(TimeSpan now)
    {
        var query = EntityQueryEnumerator<GeneticAuraEmitterComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var aura, out var xform))
        {
            if (EntityManager.IsQueuedForDeletion(uid) || aura.NextPulse > now)
                continue;

            aura.NextPulse = now + TimeSpan.FromSeconds(2);
            var bearer = xform.ParentUid;
            if (TerminatingOrDeleted(bearer) || !_mobs.IsAlive(bearer) || _containers.IsEntityInContainer(bearer))
                continue;

            if (aura.SelfDamage is { } selfDamage)
                _damage.TryChangeDamage(bearer, selfDamage, origin: bearer, interruptsDoAfters: false);

            var position = _transform.GetMapCoordinates(uid, xform);
            foreach (var target in _geneAuraLookup.GetEntitiesInRange<MobStateComponent>(position, aura.Radius))
            {
                if (target.Owner == bearer || _mobs.IsDead(target.Owner, target.Comp) ||
                    _containers.IsEntityInContainer(target.Owner) ||
                    !_geneAuraInteraction.InRangeUnobstructed(bearer, target.Owner, aura.Radius))
                    continue;

                _damage.TryChangeDamage(target.Owner, aura.Damage, origin: bearer, interruptsDoAfters: false);
            }
        }
    }
}
