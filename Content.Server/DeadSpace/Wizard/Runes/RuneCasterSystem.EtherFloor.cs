// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.Maps;
using Content.Shared.DeadSpace.Wizard.Runes;
using Content.Shared.Movement.Components;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Wizard.Runes;

[RegisterComponent]
public sealed partial class RuneEtherFloorComponent : Component
{
    public TimeSpan End;

    public EntityUid? Bridge;
}

public sealed partial class RuneCasterSystem
{
    private static readonly ProtoId<ContentTileDefinition> EtherTile = "FloorGlass";
    private static readonly EntProtoId EtherVisual = "RuneEtherTile";
    private static readonly TimeSpan EtherLinger = TimeSpan.FromSeconds(2.5);

    private readonly List<EtherPad> _etherPads = new();
    private ushort _etherTileId;
    private bool _etherTileReady;

    private void UpdateEtherFloor()
    {
        var now = Timing.CurTime;
        var walking = EntityQueryEnumerator<RuneEtherFloorComponent>();
        while (walking.MoveNext(out var uid, out var floor))
        {
            if (now >= floor.End || !CanWeave(uid))
            {
                RemComp<RuneEtherFloorComponent>(uid);
                continue;
            }

            LayEther(uid, floor);
        }

        for (var i = _etherPads.Count - 1; i >= 0; i--)
        {
            var pad = _etherPads[i];
            if (now < pad.FadeAt)
                continue;

            if (!TerminatingOrDeleted(pad.Visual))
                QueueDel(pad.Visual);

            if (TryComp<MapGridComponent>(pad.Grid, out var grid) &&
                _map.TryGetTileRef(pad.Grid, grid, pad.Index, out var current) &&
                current.Tile.TypeId == EtherTileId())
                _map.SetTile(pad.Grid, grid, pad.Index, pad.Original);

            _etherPads.RemoveAt(i);
        }
    }

    private void GrantEtherFloor(EntityUid uid, float seconds)
    {
        if (seconds <= 0f)
            return;

        var floor = EnsureComp<RuneEtherFloorComponent>(uid);
        var end = Timing.CurTime + TimeSpan.FromSeconds(seconds);
        if (end > floor.End)
            floor.End = end;

        _status.TryUpdateStatusEffectDuration(uid, "StatusEffectPressureImmunity", TimeSpan.FromSeconds(seconds));
        LayEther(uid, floor);
    }

    private void LayEther(EntityUid uid, RuneEtherFloorComponent floor)
    {
        var map = _transform.GetMapCoordinates(uid);
        if (map.MapId == MapId.Nullspace)
            return;

        if (_map.TryFindGridAt(map, out var gridUid, out var grid))
        {
            PlaceEther(uid, gridUid, grid, _map.CoordinatesToTile(gridUid, grid, map));
            return;
        }

        EntityUid bridgeUid;
        MapGridComponent bridgeGrid;
        if (floor.Bridge is not { } bridge || TerminatingOrDeleted(bridge) || !TryComp(bridge, out MapGridComponent? existing))
        {
            var created = _map.CreateGridEntity(map.MapId);
            floor.Bridge = created.Owner;
            bridgeUid = created.Owner;
            bridgeGrid = created.Comp;
        }
        else
        {
            bridgeUid = bridge;
            bridgeGrid = existing;
        }

        gridUid = bridgeUid;
        grid = bridgeGrid;

        var index = _map.CoordinatesToTile(gridUid, grid, map);
        PlaceEther(uid, gridUid, grid, index);
        if (Transform(uid).GridUid == gridUid)
            return;

        Vector2 velocity = default;
        var moving = TryComp(uid, out PhysicsComponent? body);
        if (moving && body != null)
            velocity = _physics.GetMapLinearVelocity(uid, body);

        _transform.SetCoordinates(uid, _map.MapToGrid(gridUid, map));
        if (moving && body != null)
            _physics.SetLinearVelocity(uid, velocity, body: body);
    }

    private void PlaceEther(EntityUid walker, EntityUid gridUid, MapGridComponent grid, Vector2i index)
    {
        var step = FacingStep(walker);
        var side = new Vector2i(-step.Y, step.X);
        PlaceOneEther(gridUid, grid, index);
        for (var i = 1; i <= 4; i++)
        {
            var ahead = index + step * i;
            PlaceOneEther(gridUid, grid, ahead);
            if (i > 2)
                continue;

            PlaceOneEther(gridUid, grid, ahead + side);
            PlaceOneEther(gridUid, grid, ahead - side);
        }
    }

    private Vector2i FacingStep(EntityUid uid)
    {
        Vector2 dir;
        if (TryComp<InputMoverComponent>(uid, out var mover) && mover.WishDir.LengthSquared() > 0.0001f)
            dir = mover.WishDir;
        else if (TryComp(uid, out PhysicsComponent? body) &&
                 _physics.GetMapLinearVelocity(uid, body) is var vel &&
                 vel.LengthSquared() > 0.08f)
            dir = vel;
        else
            dir = _transform.GetWorldRotation(uid).ToWorldVec();

        if (dir.LengthSquared() < 0.0001f)
            dir = new Vector2(0f, 1f);

        if (Math.Abs(dir.X) > Math.Abs(dir.Y))
            return new Vector2i(Math.Sign(dir.X), 0);

        return new Vector2i(0, Math.Sign(dir.Y));
    }

    private void PlaceOneEther(EntityUid gridUid, MapGridComponent grid, Vector2i index)
    {
        var now = Timing.CurTime;
        foreach (var pad in _etherPads)
        {
            if (pad.Grid != gridUid || pad.Index != index)
                continue;

            pad.FadeAt = now + EtherLinger;
            return;
        }

        if (!_map.TryGetTileRef(gridUid, grid, index, out var tile) || !_turf.IsSpace(tile))
            return;

        var tileId = EtherTileId();
        if (tileId == 0)
            return;

        _map.SetTile(gridUid, grid, index, new Tile(tileId));
        var visual = SpawnAttachedTo(EtherVisual, _map.GridTileToLocal(gridUid, grid, index));
        _etherPads.Add(new EtherPad(gridUid, index, tile.Tile, visual, now + EtherLinger));
    }

    private ushort EtherTileId()
    {
        if (_etherTileReady)
            return _etherTileId;

        _etherTileReady = true;
        if (_tileDefinitions.TryGetDefinition(EtherTile, out var definition))
            _etherTileId = definition.TileId;

        return _etherTileId;
    }

    private sealed class EtherPad
    {
        public readonly EntityUid Grid;
        public readonly Vector2i Index;
        public readonly Tile Original;
        public readonly EntityUid Visual;
        public TimeSpan FadeAt;

        public EtherPad(EntityUid grid, Vector2i index, Tile original, EntityUid visual, TimeSpan fadeAt)
        {
            Grid = grid;
            Index = index;
            Original = original;
            Visual = visual;
            FadeAt = fadeAt;
        }
    }
}
