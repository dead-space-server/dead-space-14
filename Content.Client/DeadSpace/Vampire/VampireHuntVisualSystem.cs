// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Client.Actions;
using Content.Shared.DeadSpace.Vampire;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Vampire;

public sealed partial class VampireHuntVisualSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    [Dependency] private SpriteSystem _sprites = default!;
    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private VampireBarrierSystem _barrier = default!;

    public override void Initialize()
    {
        base.Initialize();
        _overlays.AddOverlay(new VampireHuntOverlay(EntityManager, _player, _timing, _transform, _sprites));
        _overlays.AddOverlay(new VampireBarrierOverlay(_sprites, _actions, _transform, _barrier));
    }

    public override void Shutdown()
    {
        _overlays.RemoveOverlay<VampireHuntOverlay>();
        _overlays.RemoveOverlay<VampireBarrierOverlay>();
        base.Shutdown();
    }
}
