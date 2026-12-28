// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared.DeadSpace.Vampire;

public enum VampireClan : byte
{
    Nosferatu,
    Brujah,
    Tremere,
}

public sealed partial class VampireFeedActionEvent : EntityTargetActionEvent;
public sealed partial class VampireStrikeActionEvent : EntityTargetActionEvent;
public sealed partial class VampireBloodHexActionEvent : EntityTargetActionEvent;
public sealed partial class VampireMendActionEvent : InstantActionEvent;
public sealed partial class VampireObfuscateActionEvent : InstantActionEvent;
public sealed partial class VampireShadowStepActionEvent : WorldTargetActionEvent;
public sealed partial class VampireHeartbeatActionEvent : InstantActionEvent;
public sealed partial class VampireRushActionEvent : WorldTargetActionEvent;
public sealed partial class VampireFrenzyActionEvent : InstantActionEvent;
public sealed partial class VampireBrandActionEvent : EntityTargetActionEvent;
public sealed partial class VampireWardActionEvent : WorldTargetActionEvent;

[Serializable, NetSerializable]
public sealed partial class VampireFeedDoAfterEvent : SimpleDoAfterEvent
{
    public int Sips;
}

public sealed partial class VampireCodexActionEvent : InstantActionEvent;

public enum VampireRite : byte { Bind, Embrace, Devour }

public sealed partial class VampireRiteActionEvent : EntityTargetActionEvent
{
    [DataField] public VampireRite Rite;
}

[Serializable, NetSerializable]
public sealed partial class VampireRiteDoAfterEvent : SimpleDoAfterEvent
{
    public VampireRite Rite;
}

public enum VampireEffect : byte
{
    Heal, Haste, Cloak, Sense, Veil, Call, Recall, Sanguine,
    Damage, Drain, Slow, Silence, Terror, Repel, Pull, Daze, Mark, Rouse, Soothe, Command,
    Blink, Dash, Glyph, Decoy, Blackout, ShadowSnare, Hunt,
    DeepMend, Rebirth, Puppet, Lure, Camouflage, Bloodquake, Eruption,
    Mesmerize, BatForm, BloodForm, Familiar, FamiliarPuppet, BloodTrail, HonkSlip, HonkPie, HonkParade,
    Claws, Tendrils, BloodBarrier, BloodArmor, Pacify, RunningDecoy, OrganTrophy, TrophySkull, LeapingMark, FamiliarSwap,
    HealingCoffin, HoundForm, BatShriek, HoundPounce,
    BloodBond, MassHysteria, EternalDarkness,
    BloodTithe, ScarletSynod, BloodMarch, BlindNight,
    BloodDetonation, SigilReturn, LivingRam, BloodChallenge, DreadFlight, VeiledReflex,
    DarkTrip, StolenWhisper, VaultMist, ColdPanic,
}

[DataDefinition]
public sealed partial class VampireInvocation
{
    [DataField] public VampireEffect Effect;
    [DataField] public float Blood;
    [DataField] public float Magnitude;
    [DataField] public float Seconds;
    [DataField] public float Range = 4;
    [DataField] public bool Overt;
    [DataField] public bool RequiresCompatibleBlood;
}

public sealed partial class VampireSelfInvocationEvent : InstantActionEvent
{
    [DataField(required: true)] public VampireInvocation Spell = default!;
}

public sealed partial class VampireCommuneActionEvent : InstantActionEvent;
public sealed partial class VampireFamiliarControlEvent : InstantActionEvent;

public sealed partial class VampireTargetInvocationEvent : EntityTargetActionEvent
{
    [DataField(required: true)] public VampireInvocation Spell = default!;
}

public sealed partial class VampireWorldInvocationEvent : WorldTargetActionEvent
{
    [DataField(required: true)] public VampireInvocation Spell = default!;
}

[Serializable, NetSerializable]
public sealed partial class VampireRecallDoAfterEvent : DoAfterEvent
{
    public readonly NetEntity Action;

    public VampireRecallDoAfterEvent(NetEntity action)
    {
        Action = action;
    }

    public override DoAfterEvent Clone() => new VampireRecallDoAfterEvent(Action);
}

[Serializable, NetSerializable]
public enum VampireHavenVisuals : byte
{
    AwakeningShadow,
}

[Serializable, NetSerializable]
public sealed partial class VampireBloodPackDoAfterEvent : SimpleDoAfterEvent;
