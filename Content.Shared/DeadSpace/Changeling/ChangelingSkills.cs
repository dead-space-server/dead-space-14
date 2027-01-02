// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Hands;
using Content.Shared.Interaction.Events;
using Content.Shared.Item;
using Content.Shared.Speech;
using Content.Shared.Standing;
using Content.Shared.Throwing;
using Content.Shared.Humanoid;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Nutrition.Prototypes;
using System.Numerics;
using Robust.Shared.Map;
using Robust.Shared.Serialization;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.DeadSpace.Changeling;

public static class ChangelingSkills
{
    public static readonly ProtoId<SatiationTypePrototype> BiomassType = "Chemicals";

    public static bool IsIpc(IEntityManager entities, EntityUid entity)
        => entities.TryGetComponent<HumanoidAppearanceComponent>(entity, out var appearance) && appearance.Species == "IPC";

    public static float Reserve(IEntityManager entities, EntityUid body)
        => entities.TryGetComponent<SatiationComponent>(body, out var needs)
            ? entities.System<SatiationSystem>().GetValueOrNull((body, needs), BiomassType) ?? 0
            : 0;

    public static readonly HashSet<EntProtoId> AllowedFauna =
    [
        "MobMouse", "MobMouse1", "MobMouse2", "MobCorgiMouse", "MobSlug", "MobMoproach", "MobFrog",
        "MobCockroach", "MobBat", "MobParrot", "MobCrab", "MobChicken", "MobChicken1", "MobChicken2",
        "MobDuckMallard", "MobDuckWhite", "MobDuckBrown", "MobGoose", "MobPossum", "MobRaccoon", "MobSnake",
        "MobHamster", "MobFerret", "MobPig", "MobSheep", "MobCat", "MobLizard", "MobCatCalico", "MobCatKitten",
        "MobPenguin", "MobFenek", "MobTurtle", "MobSnail", "MobScurret", "MobBingus", "MobCarp", "MobCarpRainbow",
    ];

    public static readonly HashSet<string> OrganicMaterials = ["Wood", "Cloth", "Durathread", "Biomass", "Leather", "Cardboard", "Paper"];

    public static bool Breakable(IPrototypeManager _prototypes, EntityPrototype prototype)
    {
        var parents = _prototypes.EnumerateParents(prototype, includeSelf: true).Select(parent => parent.ID).ToArray();
        return !parents.Any(id => id.Contains("Reinforced", StringComparison.OrdinalIgnoreCase)) &&
            parents.Any(id => id is "WallSolid" or "WallSolidDiagonal" or "WallSolidRust" or "WallSolidChitin" or "WallPlastitanium");
    }

    public static readonly double[] FanAngles = [-0.37, 0d, 0.37];
    public const float RegenPerMeal = 0.5f;
    public const int RushRange = 10;
    public static readonly TimeSpan Recovery = TimeSpan.FromSeconds(110);
    public static readonly TimeSpan BeamRecovery = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan DragonRecovery = TimeSpan.FromMinutes(3);

    public static int UltimateCost(string? id) => id switch
    {
        "ActionChangelingAbsoluteShield" or "ActionChangelingRush" => 28,
        "ActionChangelingAbsoluteEye" or "ActionChangelingSpearFan" => 25,
        "ActionChangelingTrueBody" or "ActionChangelingBeam" => 32,
        "ActionChangelingShadowRealm" => 30,
        "ActionChangelingHonkExit" => 20,
        _ => 0,
    };

    public static IEnumerable<EntProtoId> Abilities(ChangelingFormPrototype gene)
    {
        EntProtoId? extra = gene.Form switch
        {
            ChangelingForm.Envy => "ActionChangelingTransform",
            ChangelingForm.Hunger => "ActionChangelingDevour",
            ChangelingForm.Pride => "ActionChangelingNightVision",
            _ => null,
        };
        return extra is { } first ? gene.Actions.Prepend(first) : gene.Actions;
    }
}

[RegisterComponent, NetworkedComponent]
public sealed partial class ChangelingDiamondComponent : Component;

[RegisterComponent, NetworkedComponent]
public sealed partial class ChangelingCocoonedComponent : Component;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ChangelingThreadComponent : Component
{
    [AutoNetworkedField] public TimeSpan End;
}

public sealed partial class ChangelingCompulsionSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ChangelingCompelledComponent, InteractionAttemptEvent>(OnInteract);
        SubscribeLocalEvent<ChangelingCompelledComponent, AttackAttemptEvent>(OnAttack);
        SubscribeLocalEvent<ChangelingCompelledComponent, SpeakAttemptEvent>(Block);
        SubscribeLocalEvent<ChangelingCompelledComponent, DownAttemptEvent>(Block);
        SubscribeLocalEvent<ChangelingCompelledComponent, UseAttemptEvent>(Block);
        SubscribeLocalEvent<ChangelingCompelledComponent, PickupAttemptEvent>(Block);
        SubscribeLocalEvent<ChangelingCompelledComponent, DropAttemptEvent>(Block);
        SubscribeLocalEvent<ChangelingCompelledComponent, ThrowAttemptEvent>(Block);
    }

    private void OnInteract(Entity<ChangelingCompelledComponent> ent, ref InteractionAttemptEvent args)
        => args.Cancelled = true;

    private void OnAttack(Entity<ChangelingCompelledComponent> ent, ref AttackAttemptEvent args)
        => args.Cancel();

    private void Block(EntityUid uid, ChangelingCompelledComponent comp, CancellableEntityEventArgs args)
        => args.Cancel();
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ChangelingCompelledComponent : Component
{
    [AutoNetworkedField] public EntityUid Source;
    public EntityUid? Controller;
    [AutoNetworkedField] public TimeSpan Until;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ChangelingVitalsComponent : Component
{
    public override bool SendOnlyToOwner => true;
    [AutoNetworkedField] public ChangelingMorphEntry[] Animals = [];
    [AutoNetworkedField] public bool Shell;
    [AutoNetworkedField] public bool Masquerade;
    [AutoNetworkedField] public int BeamMeals;
    [AutoNetworkedField] public bool DigestOnly;
    [AutoNetworkedField] public bool Chitin;
    [AutoNetworkedField] public NetEntity? Eye;
    [AutoNetworkedField] public NetEntity[] Watched = [];
    [AutoNetworkedField] public MapCoordinates[] Prey = [];
    [AutoNetworkedField] public MapCoordinates? WatchPoint;
}

[Serializable, NetSerializable]
public enum ChangelingStrike : byte
{
    Quake,
    Lance,
    Shove,
}

[Serializable, NetSerializable]
public sealed class ChangelingStrikeEvent(ChangelingStrike kind, MapCoordinates origin, Vector2 delta) : EntityEventArgs
{
    public readonly ChangelingStrike Kind = kind;
    public readonly MapCoordinates Origin = origin;
    public readonly Vector2 Delta = delta;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class ChangelingEyeMarkerComponent : Component;

[RegisterComponent, NetworkedComponent]
public sealed partial class ChangelingResinComponent : Component;

public sealed partial class ChangelingBiomassSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ChangelingVitalsComponent, ModifySatiationRateEvent>(OnChangeRate);
    }

    private void OnChangeRate(Entity<ChangelingVitalsComponent> ent, ref ModifySatiationRateEvent args)
    {
        if (args.Type == ChangelingSkills.BiomassType)
        {
            args.Rate = ent.Comp.DigestOnly ? 0 : args.Rate + ent.Comp.BeamMeals * ChangelingSkills.RegenPerMeal;
            if (ent.Comp.Chitin)
                args.Rate *= 0.5f;
        }
    }
}
