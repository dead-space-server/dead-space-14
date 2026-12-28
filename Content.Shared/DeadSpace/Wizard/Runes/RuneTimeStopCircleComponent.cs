// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.DeadSpace.Wizard.Runes;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class RuneTimeStopCircleComponent : Component
{
    public Vector2 Origin;

    [AutoNetworkedField]
    public float Radius;

    [AutoNetworkedField]
    public float Expand = 1.15f;

    public MapId MapId;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField]
    public TimeSpan Started;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField]
    public TimeSpan End;

    [AutoNetworkedField]
    public EntityUid Caster;

    public List<RuneHeldHitscan> Held = new();

    public float WaveRadius(TimeSpan now)
    {
        return Wave(Radius, Started, Expand, End, now);
    }

    public static float Wave(float radius, TimeSpan started, float expand, TimeSpan end, TimeSpan now)
    {
        if (radius <= 0f || expand <= 0.05f)
            return 0f;

        var grow = TimeSpan.FromSeconds(expand);
        var age = now - started;
        if (age <= TimeSpan.Zero)
            return 0f;

        if (age < grow)
            return radius * (float) (age.TotalSeconds / expand);

        if (now < end)
            return radius;

        var back = now - end;
        if (back >= grow)
            return 0f;

        return radius * (1f - (float) (back.TotalSeconds / expand));
    }
}

public sealed class RuneHeldHitscan
{
    public string Proto = "";
    public MapCoordinates From;
    public Vector2 Direction;
    public float MaxDistance;
    public EntityUid Gun;
    public EntityUid? Shooter;
    public EntityUid? Target;
    public List<EntityUid>? Ignored;
}
