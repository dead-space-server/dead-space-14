// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.EntityEffects;

namespace Content.Shared.DeadSpace.Vampire;

public sealed partial class VampireHolyWaterEffect : EntityEffectBase<VampireHolyWaterEffect>
{
    [DataField] public bool Scream;
}

public sealed partial class VampireHolyWaterEffectSystem : EntityEffectSystem<VampireVitalsComponent, VampireHolyWaterEffect>
{
    protected override void Effect(Entity<VampireVitalsComponent> entity, ref EntityEffectEvent<VampireHolyWaterEffect> args)
    {
        var exposure = new VampireHolyWaterExposureEvent(args.Effect.Scream);
        RaiseLocalEvent(entity, ref exposure);
    }
}

[ByRefEvent]
public readonly record struct VampireHolyWaterExposureEvent(bool Scream);
