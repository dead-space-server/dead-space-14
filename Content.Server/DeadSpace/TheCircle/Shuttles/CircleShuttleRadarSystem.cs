// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DeadSpace.Lavaland.Components;
using Content.Server.Shuttles.Systems;
using Content.Shared.DeadSpace.TheCircle.Shuttles;
using Content.Shared.Shuttles.Components;

namespace Content.Server.DeadSpace.TheCircle.Shuttles;

/// <summary>Keeps the Circle's shuttles off radars and mass scanners while they are on Tau Volantis.</summary>
public sealed partial class CircleShuttleRadarSystem : EntitySystem
{
    [Dependency] private ShuttleSystem _shuttle = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CirclePrimaryShuttleComponent, EntParentChangedMessage>(OnPrimaryMoved);
        SubscribeLocalEvent<CircleSecondaryShuttleComponent, EntParentChangedMessage>(OnSecondaryMoved);
    }

    private void OnPrimaryMoved(Entity<CirclePrimaryShuttleComponent> ent, ref EntParentChangedMessage args)
    {
        UpdateRadar(ent, args.Transform.MapUid);
    }

    private void OnSecondaryMoved(Entity<CircleSecondaryShuttleComponent> ent, ref EntParentChangedMessage args)
    {
        UpdateRadar(ent, args.Transform.MapUid);
    }

    private void UpdateRadar(EntityUid shuttle, EntityUid? map)
    {
        if (TerminatingOrDeleted(shuttle))
            return;

        if (HasComp<LavalandMapComponent>(map))
        {
            // A shuttle that hid by itself stays hidden after it leaves.
            if (TryComp<IFFComponent>(shuttle, out var iff) && (iff.Flags & IFFFlags.Hide) != 0)
                return;

            _shuttle.AddIFFFlag(shuttle, IFFFlags.Hide);
            EnsureComp<CircleShuttleHiddenComponent>(shuttle);
        }
        else if (RemComp<CircleShuttleHiddenComponent>(shuttle))
        {
            _shuttle.RemoveIFFFlag(shuttle, IFFFlags.Hide);
        }
    }
}

/// <summary>The shuttle was hidden by the planet and is shown again once it leaves.</summary>
[RegisterComponent, Access(typeof(CircleShuttleRadarSystem))]
public sealed partial class CircleShuttleHiddenComponent : Component;
