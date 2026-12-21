// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Damage;
using Content.Shared.DeadSpace.Lavaland.ChromiteCaves;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared.DeadSpace.Lavaland;

/// <summary>
/// Day/night cycle of a lavaland planet. Phases run in order and loop; the ambient light fades
/// between their colors over <see cref="TransitionTime"/>.
/// </summary>
[DataDefinition]
public sealed partial class LavalandDayCycleConfig
{
    [DataField]
    public bool Enabled = true;

    /// <summary>How long the light takes to fade into the next phase color.</summary>
    [DataField]
    public TimeSpan TransitionTime = TimeSpan.FromSeconds(60);

    /// <summary>How often the faded light color is sent to clients during a transition.</summary>
    [DataField]
    public TimeSpan LightUpdateInterval = TimeSpan.FromSeconds(1);

    /// <summary>Index of the phase the planet starts in.</summary>
    [DataField]
    public int StartPhase;

    [DataField]
    public List<LavalandDayPhase> Phases = new();
}

[DataDefinition]
public sealed partial class LavalandDayPhase
{
    [DataField]
    public TimeSpan Duration = TimeSpan.FromMinutes(15);

    /// <summary>Ambient light of the map in this phase. Black means nothing is visible without a light source.</summary>
    [DataField]
    public Color LightColor = Color.FromHex("#A34931");

    /// <summary>Announcement shown to everyone on the map when the phase begins. Null for none.</summary>
    [DataField]
    public LocId? Message;

    [DataField]
    public Color MessageColor = Color.OrangeRed;

    [DataField]
    public SoundSpecifier? Sound;

    /// <summary>GPS shows garbage and the sensor tablet loses and scatters its marks.</summary>
    [DataField]
    public bool JamTrackers;

    /// <summary>Jaunters do nothing, including the automatic chasm save.</summary>
    [DataField]
    public bool BlockJaunter;

    /// <summary>Released lantern wisps leave their owner and lead them to the outpost.</summary>
    [DataField]
    public bool WispGuide;

    /// <summary>
    /// Light of the chromite caves during this phase. Null: a phase that can turn into a deep night is a night,
    /// any other phase is a day (a deep night in the caves).
    /// </summary>
    [DataField]
    public LavalandCavesMode? CavesMode;

    /// <summary>With some chance this phase turns into a deep night for a while. Null for never.</summary>
    [DataField]
    public LavalandDeepNightConfig? DeepNight;
}

/// <summary>
/// Deep night: with its announcement the moon hides for <see cref="Duration"/> - the light dies, equipment fails at
/// once and the darkness burns; then the usual night goes on for <see cref="AfterDuration"/>.
/// </summary>
[DataDefinition]
public sealed partial class LavalandDeepNightConfig
{
    [DataField]
    public float Chance = 0.3f;


    [DataField]
    public TimeSpan Duration = TimeSpan.FromMinutes(5);

    /// <summary>Usual night after the deep one.</summary>
    [DataField]
    public TimeSpan AfterDuration = TimeSpan.FromMinutes(10);

    [DataField]
    public Color LightColor = Color.Black;


    [DataField]
    public LocId? Message;

    [DataField]
    public LocId? EndMessage;

    [DataField]
    public Color MessageColor = Color.FromHex("#8a1c1c");


    [DataField]
    public SoundSpecifier? Sound;

    [DataField]
    public bool JamTrackers = true;

    [DataField]
    public bool BlockJaunter = true;

    [DataField]
    public bool WispGuide = true;

    /// <summary>Night vision just does not turn on.</summary>
    [DataField]
    public bool BlockNightVision = true;

    /// <summary>The lava stops glowing.</summary>
    [DataField]
    public bool SuppressLavaLight = true;

    /// <summary>PDA light: dies after this long, then cannot be turned on for <see cref="PdaLightCooldown"/>.</summary>
    [DataField]
    public TimeSpan PdaLightTime = TimeSpan.FromSeconds(10);

    [DataField]
    public TimeSpan PdaLightCooldown = TimeSpan.FromMinutes(3);

    /// <summary>Helmet lights (hardsuits and the like).</summary>
    [DataField]
    public TimeSpan HelmetLightTime = TimeSpan.FromSeconds(25);

    [DataField]
    public TimeSpan HelmetLightCooldown = TimeSpan.FromMinutes(3);

    /// <summary>Other flashlights (the seclite included): after this long the battery dies.</summary>
    [DataField]
    public TimeSpan FlashlightTime = TimeSpan.FromSeconds(60);

    /// <summary>A flare lit in the deep night burns out this fast (and fades in <see cref="FlareFadeTime"/>).</summary>
    [DataField]
    public TimeSpan FlareTime = TimeSpan.FromSeconds(20);

    [DataField]
    public TimeSpan FlareFadeTime = TimeSpan.FromSeconds(0.5);

    /// <summary>A bonfire burning in the deep night falls apart into firewood after this long.</summary>
    [DataField]
    public TimeSpan BonfireTime = TimeSpan.FromSeconds(5);

    /// <summary>Released lantern wisps shine this much in the deep night.</summary>
    [DataField]
    public float WispLightRadius = 10f;

    [DataField]
    public float WispLightEnergy = 3f;

    /// <summary>How long a player may stay out of any light before the darkness starts to burn.</summary>
    [DataField]
    public TimeSpan DarknessGrace = TimeSpan.FromSeconds(15);

    [DataField]
    public TimeSpan DarknessInterval = TimeSpan.FromSeconds(15);

    /// <summary>Dealt each interval in the dark, only while the player is not yet critical.</summary>
    [DataField]
    public DamageSpecifier DarknessDamage = new()
    {
        DamageDict = new() { { "Heat", 25 } },
    };

    /// <summary>Lights farther than this are not looked at.</summary>
    [DataField]
    public float LightSearchRange = 12f;

    /// <summary>Lights too weak to hold the darkness back: a match, a lighter.</summary>
    [DataField]
    public EntityWhitelist WeakLights = new()
    {
        Tags = new() { "Lighter", "Matchstick" },
    };

    /// <summary>
    /// Anyone kept above a chasm by something (the flight potion, moon boots...) may hang over it only this long;
    /// then a shadow from below drags him down. Zero turns it off.
    /// </summary>
    [DataField]
    public TimeSpan ChasmHoverTime = TimeSpan.FromSeconds(10);

    /// <summary>How long the shadow pulls before the body drops into the chasm.</summary>
    [DataField]
    public TimeSpan ShadowGrabTime = TimeSpan.FromSeconds(1.4);

    [DataField]
    public LocId ShadowGrabMessage = "lavaland-deep-night-shadow-grab";
}

public enum LavalandDeepNightStage : byte
{
    None,
    Warning,
    Active,
}

/// <summary>Current day phase of a lavaland map. Lives on the map entity.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class LavalandDayCycleComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Phase;

    [DataField, AutoNetworkedField]
    public bool JamTrackers;

    [DataField, AutoNetworkedField]
    public bool BlockJaunter;

    [DataField, AutoNetworkedField]
    public bool WispGuide;

    /// <summary>The moon is hidden: see <see cref="LavalandDeepNightConfig"/>.</summary>
    [DataField, AutoNetworkedField]
    public bool DeepNight;

    [DataField, AutoNetworkedField]
    public bool SuppressLavaLight;

    [ViewVariables]
    public LavalandDeepNightStage DeepStage;

    [ViewVariables]
    public TimeSpan DeepStartAt;

    [ViewVariables]
    public TimeSpan DeepEndAt;

    /// <summary>When the current light fade began.</summary>
    [ViewVariables]
    public TimeSpan FadeStart;

    [ViewVariables]
    public TimeSpan PhaseStart;

    [ViewVariables]
    public TimeSpan PhaseEnd;

    [ViewVariables]
    public Color FromColor;

    /// <summary>
    /// A hue laid over the nights' light from now on (the purple the lavaland's nights turn once the Celestial is
    /// beaten); the days keep their own. Null - the phases' own colours.
    /// </summary>
    [ViewVariables]
    public Color? Tint;

    /// <summary>The tinted nights' brightness is multiplied by this.</summary>
    [ViewVariables]
    public float TintBrightness = 1f;

    /// <summary>The tinted nights (a deep one too) are never darker than this, 0-1.</summary>
    [ViewVariables]
    public float TintMinBrightness = 0.08f;

    /// <summary>The current phase is a night (one that can turn deep).</summary>
    [ViewVariables]
    public bool Night;

    /// <summary>
    /// A night under the Celestial's purple: the lavaland glows as the chromite caves do, a band of twinkling specks
    /// and swarms of fireflies.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool CelestialNight;

    /// <summary>The phase's own colour the light is fading to, before the tint.</summary>
    [ViewVariables]
    public Color BaseColor;

    /// <summary>
    /// Till then the light of the whole map shimmers between two colours, as the chromite caves' pit does (the
    /// Celestial's death); then it goes back to the phase's own.
    /// </summary>
    [ViewVariables]
    public TimeSpan PulseUntil;

    [ViewVariables]
    public Color PulseA;

    [ViewVariables]
    public Color PulseB;

    [ViewVariables]
    public float PulsePeriod = 2f;

    [ViewVariables]
    public Color ToColor;

    [ViewVariables]
    public TimeSpan NextLightUpdate;

    [ViewVariables]
    public bool Fading;
}

public sealed class LavalandDayCycleSystem : EntitySystem
{
    /// <summary>True if trackers on this map are jammed by the current phase.</summary>
    public bool IsTrackerJammed(EntityUid? map)
    {
        if (TryComp<LavalandChromiteCavesComponent>(map, out var caves))
            return caves.Mode == LavalandCavesMode.DeepDark;

        return TryComp<LavalandDayCycleComponent>(map, out var cycle) && cycle.JamTrackers;
    }

    public bool IsJaunterBlocked(EntityUid? map)
    {
        return TryComp<LavalandDayCycleComponent>(map, out var cycle) && cycle.BlockJaunter;
    }

    public bool IsWispGuiding(EntityUid? map)
    {
        return TryComp<LavalandDayCycleComponent>(map, out var cycle) && cycle.WispGuide;
    }

    public bool IsDeepNight(EntityUid? map)
    {
        return TryComp<LavalandDayCycleComponent>(map, out var cycle) && cycle.DeepNight;
    }

    /// <summary>Lava on this map does not glow.</summary>
    public bool IsLavaLightSuppressed(EntityUid? map)
    {
        return TryComp<LavalandDayCycleComponent>(map, out var cycle) && cycle.DeepNight && cycle.SuppressLavaLight;
    }
}
