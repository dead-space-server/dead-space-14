// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.DeadSpace.Lavaland.Components;
using Content.Server.DeviceNetwork.Components;
using Content.Server.Power.Components;
using Content.Server.Station.Systems;
using Content.Shared.Radio.Components;
using Robust.Shared.Map;

namespace Content.Server.DeadSpace.Lavaland;

/// <summary>
/// Telecom server of the outpost: joins the radio channels of its keys on lavaland with the station's. The farther
/// from it a talker or a listener on lavaland is, the more of the words are lost.
/// </summary>
[RegisterComponent]
public sealed partial class LavalandTelecomRelayComponent : Component
{
    /// <summary>No interference this close, in tiles.</summary>
    [DataField]
    public float ClearRange = 60f;

    /// <summary>From here on it gets no worse.</summary>
    [DataField]
    public float MaxRange = 300f;

    /// <summary>Share of the letters lost at <see cref="MaxRange"/>.</summary>
    [DataField]
    public float MaxNoise = 0.8f;
}

/// <summary>A radio link through a relay: the lavaland it stands on and the map of the station it reaches.</summary>
public readonly record struct LavalandRadioLink(LavalandTelecomRelayComponent Relay, Vector2 Position, EntityUid Lavaland, MapId Station);

public sealed partial class LavalandTelecomRelaySystem : EntitySystem
{
    /// <summary>Steps of interference: everybody on the same step hears the very same garbled words.</summary>
    public const int NoiseLevels = 5;

    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StationSystem _station = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LavalandTelecomRelayComponent, MapInitEvent>(OnMapInit);
    }

    /// <summary>It carries voices only: the messenger stays the station servers' job.</summary>
    private void OnMapInit(Entity<LavalandTelecomRelayComponent> ent, ref MapInitEvent args)
    {
        RemComp<MessengerServerComponent>(ent);
        RemComp<SingletonDeviceNetServerComponent>(ent);
    }

    public bool IsOnLavaland(EntityUid uid)
    {
        return HasComp<LavalandMapComponent>(Transform(uid).MapUid);
    }

    /// <summary>The powered relay that serves this channel for someone on this map, lavaland's or the station's.</summary>
    public LavalandRadioLink? GetLink(MapId map, string channel)
    {
        var relays = EntityQueryEnumerator<LavalandTelecomRelayComponent, EncryptionKeyHolderComponent, ApcPowerReceiverComponent, TransformComponent>();
        while (relays.MoveNext(out _, out var relay, out var keys, out var power, out var xform))
        {
            if (!power.Powered || !keys.Channels.Contains(channel) || xform.MapUid is not { } lavaland)
                continue;

            var station = GetStationMap(lavaland);
            if (map == xform.MapID || map == station && map != MapId.Nullspace)
                return new LavalandRadioLink(relay, _transform.GetWorldPosition(xform), lavaland, station);
        }

        return null;
    }

    private MapId GetStationMap(EntityUid lavaland)
    {
        var outposts = EntityQueryEnumerator<LavalandOutpostComponent>();
        while (outposts.MoveNext(out var outpost))
        {
            if (outpost.Map == lavaland && Exists(outpost.Station) && _station.GetLargestGrid(outpost.Station) is { } grid)
                return Transform(grid).MapID;
        }

        return MapId.Nullspace;
    }

    /// <summary>Interference for someone at this place, from 0 to <see cref="NoiseLevels"/>; none off lavaland.</summary>
    public int GetNoiseLevel(LavalandRadioLink link, TransformComponent xform)
    {
        if (xform.MapUid != link.Lavaland)
            return 0;

        var distance = Vector2.Distance(_transform.GetWorldPosition(xform), link.Position);
        var span = Math.Max(1f, link.Relay.MaxRange - link.Relay.ClearRange);
        return (int) MathF.Ceiling(Math.Clamp((distance - link.Relay.ClearRange) / span, 0f, 1f) * NoiseLevels);
    }

    /// <summary>Share of the letters that get through at this level.</summary>
    public static float GetClarity(LavalandRadioLink link, int level)
    {
        return 1f - Math.Clamp(link.Relay.MaxNoise, 0f, 1f) * level / NoiseLevels;
    }
}
