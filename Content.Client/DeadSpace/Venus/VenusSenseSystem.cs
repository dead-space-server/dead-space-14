// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Venus;
using Content.Shared.Hands;
using Content.Shared.Item;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Venus;

public sealed partial class VenusSenseSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprites = default!;
    [Dependency] private SharedItemSystem _items = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IGameTiming _time = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private MapCoordinates[] _steps = [];
    private Vector2[] _marks = [];
    private TimeSpan _stepEnd;
    private TimeSpan _markEnd;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<VenusPulseEvent>(OnPulse);
        SubscribeLocalEvent<VenusMotherComponent, GetInhandVisualsEvent>(OnPotVisuals);
        SubscribeLocalEvent<VenusMotherComponent, AfterAutoHandleStateEvent>(OnPotState);
        _overlays.AddOverlay(new PulseOverlay(this));
    }

    private void OnPotState(Entity<VenusMotherComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (HasComp<ItemComponent>(ent))
            _items.VisualsChanged(ent.Owner);
    }

    private void OnPotVisuals(EntityUid uid, VenusMotherComponent plant, GetInhandVisualsEvent args)
    {
        if (!plant.Potted)
            return;
        var layer = _sprites.LayerMapGet(uid, "flower");
        var state = $"inhand-{args.Location.ToString().ToLowerInvariant()}";
        if (_sprites.LayerGetEffectiveRsi(uid, layer) is not { } pot || !pot.TryGetState(state, out _))
            return;
        args.Layers.Add((state, new()
        {
            State = state,
            RsiPath = pot.Path.ToString(),
            MapKeys = new() { state },
        }));
    }

    public override void Shutdown()
    {
        _overlays.RemoveOverlay<PulseOverlay>();
        base.Shutdown();
    }

    private void OnPulse(VenusPulseEvent ev)
    {
        if (ev.Steps.Length > 0)
        {
            _steps = ev.Steps;
            _stepEnd = _time.CurTime + TimeSpan.FromSeconds(0.7);
        }
        if (ev.Marks.Length > 0)
        {
            _marks = ev.Marks;
            _markEnd = _time.CurTime + TimeSpan.FromSeconds(0.9);
        }
    }

    private sealed class PulseOverlay(VenusSenseSystem sys) : Overlay
    {
        public override OverlaySpace Space => OverlaySpace.WorldSpace;

        protected override void Draw(in OverlayDrawArgs args)
        {
            var now = sys._time.CurTime;
            if (now >= sys._markEnd && now >= sys._stepEnd || sys._player.LocalEntity is not { } viewer)
                return;
            var handle = args.WorldHandle;
            if (now < sys._stepEnd)
            {
                var fade = (float) (sys._stepEnd - now).TotalSeconds;
                foreach (var at in sys._steps)
                {
                    if (at.MapId != args.MapId)
                        continue;
                    var color = Color.FromHex("#b5ef7e").WithAlpha(fade);
                    handle.DrawCircle(at.Position, 0.86f - fade, color, false);
                    handle.DrawCircle(at.Position, 0.58f - fade * 0.7f, color, false);
                }
            }

            if (now >= sys._markEnd || !sys.HasComp<VenusMotherComponent>(viewer))
                return;
            var center = sys._transform.GetWorldPosition(viewer);
            foreach (var dir in sys._marks)
            {
                var end = center + dir * 1.5f;
                var side = new Vector2(dir.Y, -dir.X) * 0.14f;
                var color = Color.FromHex("#ff9961");
                handle.DrawLine(center + dir, end, color);
                handle.DrawLine(end, end - dir * 0.22f + side, color);
                handle.DrawLine(end, end - dir * 0.22f - side, color);
            }
        }
    }
}
