// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Body.Events;
using Content.Shared.Damage.Events;
using Content.Shared.Damage.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Nutrition.EntitySystems;
using Robust.Shared.GameStates;

namespace Content.Shared.DeadSpace.Genetics;

[Serializable, Robust.Shared.Serialization.NetSerializable]
public readonly record struct GenomeAnatomy(int Arms, int Legs, int Heads = 1, int Eyes = 2)
{
    public const int Limit = 16;
    public const int HeadLimit = 4;
    public const int EyeLimit = 8;
}

[Serializable, Robust.Shared.Serialization.NetSerializable]
public readonly record struct GenomeAppendages(ushort Arms, ushort Legs, ushort Hands, ushort Feet, ushort Heads,
    ushort AtrophiedArms, ushort AtrophiedLegs);

[RegisterComponent]
public sealed partial class GeneticAtrophyComponent : Component;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class GeneticSecondaryHeadComponent : Component
{
    [AutoNetworkedField] public EntityUid? Body;
}

[ByRefEvent]
public record struct GeneticPrimaryHeadFailureEvent(bool Handled = false);

[ByRefEvent]
public readonly record struct GeneticAnatomyChangedEvent;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class GeneticPhenotypeComponent : Component
{
    [AutoNetworkedField] public float Heat = 1f;
    [AutoNetworkedField] public float Cold = 1f;
    [AutoNetworkedField] public float Cellular = 1f;
    [AutoNetworkedField] public float Walk = 1;
    [AutoNetworkedField] public float Sprint = 1;
    public float Brute = 1;
    public float Burn = 1;
    public float Bleed = 1;
    public float Clotting = 1;
    [AutoNetworkedField] public float Poison = 1;
    public float Radiation = 1;
    public float Asphyxiation = 1;
    [AutoNetworkedField] public GenomeAppendages Appendages;
    [AutoNetworkedField] public byte EyeCount = 2;
    [AutoNetworkedField] public float HungerRate = 1f;
    [AutoNetworkedField] public float ThirstRate = 1f;
    [AutoNetworkedField] public Color SkinTint = Color.Transparent;
    [AutoNetworkedField] public EntityUid? PrimaryHead;
    [AutoNetworkedField] public List<EntityUid> SecondaryHeads = new();
    [AutoNetworkedField] public List<GeneticHitPart> HitParts = new();
    [AutoNetworkedField] public float Stamina = 1;
}

public sealed partial class GeneticPhenotypeSystem : EntitySystem
{
    [Dependency] private MovementSpeedModifierSystem _movement = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<GeneticPhenotypeComponent, RefreshMovementSpeedModifiersEvent>(OnSpeed);
        SubscribeLocalEvent<GeneticPhenotypeComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<GeneticPhenotypeComponent, DamageModifyEvent>(OnDamage);
        SubscribeLocalEvent<GeneticPhenotypeComponent, BeforeStaminaDamageEvent>(OnStamina);
        SubscribeLocalEvent<GeneticPhenotypeComponent, BleedModifierEvent>(OnBleed);
        SubscribeLocalEvent<GeneticPhenotypeComponent, ModifySatiationRateEvent>(OnSatiationRate);
    }

    private void OnSpeed(Entity<GeneticPhenotypeComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(ent.Comp.Walk, ent.Comp.Sprint);
    }

    private void OnSatiationRate(Entity<GeneticPhenotypeComponent> ent, ref ModifySatiationRateEvent args)
    {
        if (args.Type == SatiationSystem.Hunger)
            args.Rate *= ent.Comp.HungerRate;
        else if (args.Type == SatiationSystem.Thirst)
            args.Rate *= ent.Comp.ThirstRate;
    }

    private void OnState(Entity<GeneticPhenotypeComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        _movement.RefreshMovementSpeedModifiers(ent);
        var refresh = new GeneticAnatomyChangedEvent();
        RaiseLocalEvent(ent, ref refresh);
    }

    private void OnStamina(Entity<GeneticPhenotypeComponent> ent, ref BeforeStaminaDamageEvent args)
    {
        if (args.Value > 0)
            args.Value *= ent.Comp.Stamina;
    }

    private void OnBleed(Entity<GeneticPhenotypeComponent> ent, ref BleedModifierEvent args)
    {
        args.BleedAmount *= ent.Comp.Bleed;
        args.BleedReductionAmount *= ent.Comp.Clotting;
    }

    private void OnDamage(Entity<GeneticPhenotypeComponent> ent, ref DamageModifyEvent args)
    {
        ScaleDamage(args, "Blunt", ent.Comp.Brute);
        ScaleDamage(args, "Slash", ent.Comp.Brute);
        ScaleDamage(args, "Piercing", ent.Comp.Brute);
        ScaleDamage(args, "Heat", ent.Comp.Burn * ent.Comp.Heat);
        ScaleDamage(args, "Cold", ent.Comp.Burn * ent.Comp.Cold);
        ScaleDamage(args, "Cellular", ent.Comp.Cellular);
        ScaleDamage(args, "Shock", ent.Comp.Burn);
        ScaleDamage(args, "Poison", ent.Comp.Poison);
        ScaleDamage(args, "Radiation", ent.Comp.Radiation);
        ScaleDamage(args, "Asphyxiation", ent.Comp.Asphyxiation);
    }

    private static void ScaleDamage(DamageModifyEvent args, string type, float scale)
    {
        if (scale != 1 && args.Damage.DamageDict.TryGetValue(type, out var value) && value > 0)
            args.Damage.DamageDict[type] = value * scale;
    }
}



