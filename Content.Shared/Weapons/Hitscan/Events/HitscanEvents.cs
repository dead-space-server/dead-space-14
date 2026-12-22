using System.Numerics;
using Content.Shared.Damage;
using Robust.Shared.Map;
using Robust.Shared.Physics; // DS14

namespace Content.Shared.Weapons.Hitscan.Events;

/// <summary>
/// Raised on the hitscan entity when "fired". This could be from reflections or from the gun. This is the catalyst that
/// other systems will listen for to actually shoot the gun.
/// </summary>
[ByRefEvent]
public record struct HitscanTraceEvent
{
    /// <summary>
    /// Location the hitscan was fired from.
    /// </summary>
    public EntityCoordinates FromCoordinates;

    /// <summary>
    /// Direction that the ray was fired towards.
    /// </summary>
    public Vector2 ShotDirection;

    /// <summary>
    /// Gun that was fired - this will always be the original weapon even if reflected.
    /// </summary>
    public EntityUid Gun;

    /// <summary>
    /// Player who shot the gun, if null the gun was fired by itself.
    /// </summary>
    public EntityUid? Shooter;

    /// <summary>
    /// Target that was being aimed at (Not necessarily hit).
    /// </summary>
    public EntityUid? Target;

    // DS14-start: collected visual trace segments for reflected hitscans.
    public List<HitscanTrace>? OutputTrace;

    public List<EntityUid>? IgnoredEntities;

    public EntityUid? ExecutionTarget;

    /// <summary>A player's own shot, to be checked against what that player saw. Reflected shots are not.</summary>
    public bool LagCompensate;
    // DS14-end
}

// DS14-start
/// <summary>
/// Broadcast after the raycast of a shot with <see cref="HitscanTraceEvent.LagCompensate"/>, to correct
/// <paramref name="Results"/>. They must stay sorted by distance.
/// </summary>
[ByRefEvent]
public readonly record struct HitscanLagCompensationEvent(
    EntityUid Shooter,
    MapId MapId,
    CollisionRay Ray,
    float MaxDistance,
    List<RayCastResults> Results);
// DS14-end

/// <summary>
/// All data known data for when a hitscan is actually fired.
/// </summary>
public record struct HitscanRaycastFiredData
{
    /// <summary>
    /// Direction that the ray was fired towards.
    /// </summary>
    public Vector2 ShotDirection;

    /// <summary>
    /// The entity that got hit, if null the raycast didn't hit anyone.
    /// </summary>
    public EntityUid? HitEntity;

    /// <summary>
    /// Gun that fired the raycast.
    /// </summary>
    public EntityUid Gun;

    /// <summary>
    /// The hitscan entity
    /// </summary>
    public EntityUid Hitscan;

    /// <summary>
    /// Player who shot the gun, if null the gun was fired by itself.
    /// </summary>
    public EntityUid? Shooter;

    /// <summary>
    /// Target that was being aimed at (Not necessarily hit).
    /// </summary>
    public EntityUid? Target;

    // DS14-start: collected visual trace segments for reflected hitscans.
    public List<HitscanTrace>? OutputTrace;

    public List<EntityUid>? IgnoredEntities;

    public MapCoordinates? HitPosition;

    public EntityUid? ExecutionTarget;

    public bool LagCompensate;
    // DS14-end
}

/// <summary>
/// Try to hit the targeted entity with a hitscan laser. Stuff like the reflection system should listen for this and
/// cancel the event if the laser was reflected.
/// </summary>
[ByRefEvent]
public struct AttemptHitscanRaycastFiredEvent
{
    /// <summary>
    /// Data for the hitscan that was fired.
    /// </summary>
    public HitscanRaycastFiredData Data;

    /// <summary>
    /// Set to true the hitscan is cancelled (e.g. due to reflection).
    /// Cancelled hitscans should not apply damage or trigger follow-up effects.
    /// </summary>
    public bool Cancelled;
}

/// <summary>
/// Raised on the targeted entity of the hitscan to allow it to respond to being struck.
/// </summary>
[ByRefEvent]
public struct HitscanRaycastStrikeEvent
{
    /// <summary>
    /// Data for the hitscan that was fired.
    /// </summary>
    public HitscanRaycastFiredData Data;
}

/// <summary>
/// Results of a hitscan raycast and will be raised on the raycast entity on itself. Stuff like the damage system should
/// listen for this. At this point we KNOW the laser hit the entity.
/// </summary>
[ByRefEvent]
public struct HitscanRaycastFiredEvent
{
    /// <summary>
    /// Data for the hitscan that was fired.
    /// </summary>
    public HitscanRaycastFiredData Data;
}

[ByRefEvent]
public record struct HitscanDamageDealtEvent
{
    /// <summary>
    /// Target that was dealt damage.
    /// </summary>
    public EntityUid Target;

    /// <summary>
    /// The amount of damage that the target was dealt.
    /// </summary>
    public DamageSpecifier DamageDealt;

    // DS14-start: expose raycast context for follow-up hitscan effects like penetration.
    public HitscanRaycastFiredData Data;
    // DS14-end
}
