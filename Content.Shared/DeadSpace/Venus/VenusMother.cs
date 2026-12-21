// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Actions;
using Content.Shared.Body.Components;
using Content.Shared.Humanoid;
using Content.Shared.Mindshield.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.ActionBlocker;
using Content.Shared.Movement.Events;
using Content.Shared.Botany.Events;
using Content.Shared.Botany.Items.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Venus;

[Serializable, NetSerializable]
public enum VenusVisual : byte { Stage, Closed, Loaded, Bloom }

[ByRefEvent]
public struct PlantAwakenedEvent
{
    public EntityUid Plant;
    public bool Handled;
}

[Serializable, NetSerializable]
public enum VenusGift : byte { Bark, Spines, Senses, Dust, Water }

[Serializable, NetSerializable]
public enum VenusSeason : byte { Spring, Summer, Autumn, Winter }

[Serializable, NetSerializable]
public enum VenusTaste : byte { Energy, Sweet, Relief, Trace, Spores }

[Serializable, NetSerializable]
public enum VenusSkill : byte
{
    Evolve, Pollen, Drink, Nectar, Thorn, Grasp, Swallow, Fold, Snare, Fruit,
    Lash, Leap, Anchor, Spray, Seed, Root, Crown, Maw, Vine,
    Flavour, Season, Bloom, Gift, Offer, Accept, Share, Burst, Knock, Disguise
}

public sealed partial class VenusInstantEvent : InstantActionEvent
{
    [DataField(required: true)] public VenusSkill Skill;
}

public sealed partial class VenusTargetEvent : EntityTargetActionEvent
{
    [DataField(required: true)] public VenusSkill Skill;
}

public sealed partial class VenusGroundEvent : WorldTargetActionEvent
{
    [DataField(required: true)] public VenusSkill Skill;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class VenusMotherComponent : Component
{
    [DataField, AutoNetworkedField] public int Stage = 1;
    [DataField, AutoNetworkedField] public int Water = 30;
    [DataField, AutoNetworkedField] public int Food = 5;
    [DataField, AutoNetworkedField] public bool Planted;
    [DataField, AutoNetworkedField] public bool Potted;
    [DataField, AutoNetworkedField] public bool Full;
    [DataField, AutoNetworkedField] public int Crown;
    [DataField, AutoNetworkedField] public int Maw;
    [DataField, AutoNetworkedField] public int Root;
    [DataField, AutoNetworkedField] public int Vine;
    [DataField, AutoNetworkedField] public bool Braced;
    [DataField, AutoNetworkedField] public VenusTaste Taste;
    [DataField, AutoNetworkedField] public VenusGift Gift;
    [DataField, AutoNetworkedField] public VenusSeason Season;
    [DataField, AutoNetworkedField] public bool Blooming;
    public static float Range(VenusSkill skill) => skill switch
    {
        VenusSkill.Pollen or VenusSkill.Offer => 3,
        VenusSkill.Swallow => 1.5f,
        VenusSkill.Grasp or VenusSkill.Thorn => 6,
        VenusSkill.Leap or VenusSkill.Snare => 5,
        _ => 0,
    };

    public static float Radius(VenusSkill skill) => skill switch
    {
        VenusSkill.Burst => 3f,
        VenusSkill.Lash => 3f,
        VenusSkill.Spray => 4f,
        VenusSkill.Snare => 1.15f,
        _ => 0f,
    };

    public static int Cost(VenusSkill skill) => skill switch
    {
        VenusSkill.Pollen => 6,
        VenusSkill.Bloom => 15,
        VenusSkill.Thorn or VenusSkill.Leap => 3,
        VenusSkill.Snare or VenusSkill.Lash => 5,
        VenusSkill.Spray => 10,
        _ => 0,
    };

    public int NeedWater => Stage == 1 ? 40 : 70;
    public int NeedFood => Stage == 1 ? 25 : 60;
    public bool Ready => Stage < 3 && Planted && Water >= NeedWater && Food >= NeedFood && !Full;
    public string Status() => Loc.GetString(Stage == 3 ? "venus-adult" : "venus-progress",
        ("water", Water), ("food", Food), ("w", NeedWater), ("f", NeedFood),
        ("stage", Stage), ("state", Loc.GetString(Full ? "venus-digesting" :
            !Planted ? "venus-transplant" : Ready ? "venus-ready" : "venus-nourish")));
}

[RegisterComponent, NetworkedComponent]
public sealed partial class VenusBedComponent : Component
{
    public EntityUid? Occupant;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class VenusRootedComponent : Component;

[RegisterComponent, NetworkedComponent]
public sealed partial class VenusServantComponent : Component
{
    public EntityUid Mind;
    public EntityUid Mother;
    public EntityUid? Action;
    public VenusGift? Gift;
    public VenusGift? Pending;
    public TimeSpan Until;
    public TimeSpan NextSpines;
}

[RegisterComponent, NetworkedComponent]
[AutoGenerateComponentState]
public sealed partial class VenusCaptiveComponent : Component
{
    [DataField, AutoNetworkedField] public TimeSpan Deadline;
    public EntityUid? Action;
}

public sealed partial class SharedVenusSystem : EntitySystem
{
    public static readonly EntProtoId Flower = "PottedPlant10";
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private MobStateSystem _mobs = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<VenusRootedComponent, UpdateCanMoveEvent>(OnCanMove);
        SubscribeLocalEvent<VenusRootedComponent, ComponentStartup>(Changed);
        SubscribeLocalEvent<VenusRootedComponent, ComponentShutdown>(Changed);
        SubscribeLocalEvent<VenusBedComponent, PlantingSeedAttemptEvent>(OnPlant, before: [typeof(BotanySeedSystem)]);
    }

    private void OnPlant(Entity<VenusBedComponent> ent, ref PlantingSeedAttemptEvent args) => args.Cancel();

    private void OnCanMove(Entity<VenusRootedComponent> ent, ref UpdateCanMoveEvent args)
    {
        if (ent.Comp.LifeStage <= ComponentLifeStage.Running)
            args.Cancel();
    }

    private void Changed<T>(Entity<VenusRootedComponent> ent, ref T args) => _blocker.UpdateCanMove(ent);

    public bool Suitable(EntityUid owner, EntityUid target, VenusSkill skill)
    {
        if (owner == target || !Exists(target) || !TryComp<VenusMotherComponent>(owner, out var mother) ||
            !HasComp<Content.Shared.Mobs.Components.MobStateComponent>(target) ||
            CompOrNull<HumanoidAppearanceComponent>(target)?.Species == "IPC" ||
            HasComp<VenusCaptiveComponent>(target))
            return false;

        if (skill == VenusSkill.Offer)
            return HasComp<VenusServantComponent>(target) && _mobs.IsAlive(target);
        if (HasComp<VenusServantComponent>(target))
            return false;

        return skill switch
        {
            VenusSkill.Pollen => _mobs.IsAlive(target) && HasComp<HumanoidAppearanceComponent>(target) &&
                !HasComp<MindShieldComponent>(target) && TryComp<InternalsComponent>(target, out var breath) &&
                breath.BreathTools.Count == 0,
            VenusSkill.Swallow => !mother.Full && HasComp<HumanoidAppearanceComponent>(target) &&
                Comp<HumanoidAppearanceComponent>(target).Species.Id is not ("Skeleton" or "SuperSoldier" or "Gingerbread"),
            _ => !_mobs.IsDead(target),
        };
    }
}

[Serializable, NetSerializable]
public sealed class VenusPulseEvent(Robust.Shared.Map.MapCoordinates[] steps, System.Numerics.Vector2[] marks) : EntityEventArgs
{
    public readonly Robust.Shared.Map.MapCoordinates[] Steps = steps;
    public readonly System.Numerics.Vector2[] Marks = marks;
}
