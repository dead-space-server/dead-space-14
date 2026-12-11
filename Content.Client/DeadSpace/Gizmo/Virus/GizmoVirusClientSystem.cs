// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo.Components;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Gizmo.Virus;

public sealed class GizmoVirusClientSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IUserInterfaceManager _ui = default!;

    private static readonly TimeSpan BindWindow = TimeSpan.FromSeconds(2);

    private readonly Dictionary<EntityUid, GizmoVirusEffect> _bound = new();
    private readonly Dictionary<EntityUid, TimeSpan> _pending = new();
    private readonly HashSet<BaseWindow> _known = new();
    private readonly HashSet<EntityUid> _missed = new();
    private readonly List<EntityUid> _drop = new();

    public override void Shutdown()
    {
        base.Shutdown();
        foreach (var effect in _bound.Values)
            Detach(effect);
        _bound.Clear();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);
        if (!_timing.IsFirstTimePredicted)
            return;

        var now = _timing.RealTime;
        var current = _ui.WindowRoot.Children.OfType<BaseWindow>().Where(w => w.IsOpen).ToList();
        var fresh = current.Where(w => !_known.Contains(w)).ToList();
        _known.Clear();
        _known.UnionWith(current);

        var query = EntityQueryEnumerator<GizmoVirusComponent, UserInterfaceComponent>();
        while (query.MoveNext(out var uid, out _, out var ui))
        {
            if (ui.ClientOpenInterfaces.Count == 0)
            {
                _pending.Remove(uid);
                _missed.Remove(uid);
                continue;
            }

            if (!_bound.ContainsKey(uid) && !_pending.ContainsKey(uid) && !_missed.Contains(uid))
                _pending[uid] = now;
        }

        foreach (var window in fresh)
        {
            var match = _pending.OrderBy(p => p.Value).Select(p => (EntityUid?) p.Key).FirstOrDefault();
            if (match is not { } uid || !TryComp<GizmoVirusComponent>(uid, out var virus))
                break;

            _pending.Remove(uid);
            Attach(uid, window, virus.Kind);
        }

        _drop.Clear();
        foreach (var (uid, effect) in _bound)
        {
            if (!effect.Target.IsOpen || effect.Target.Parent == null || !HasComp<GizmoVirusComponent>(uid))
                _drop.Add(uid);
            else
                effect.Track();
        }

        foreach (var uid in _drop)
        {
            Detach(_bound[uid]);
            _bound.Remove(uid);
        }

        foreach (var uid in _pending.Where(p => now - p.Value > BindWindow).Select(p => p.Key).ToList())
        {
            _pending.Remove(uid);
            _missed.Add(uid);
        }
    }

    private void Attach(EntityUid uid, BaseWindow window, GizmoDiskKind kind)
    {
        GizmoVirusEffect effect = kind switch
        {
            GizmoDiskKind.VirusGlitch => new GizmoGlitchEffect(),
            GizmoDiskKind.VirusAdware => new GizmoAdwareEffect(),
            _ => new GizmoSpiderEffect(),
        };

        effect.Target = window;
        _ui.PopupRoot.AddChild(effect);
        effect.Track();
        _bound[uid] = effect;
    }

    private static void Detach(GizmoVirusEffect effect)
    {
        effect.Restore();
        effect.Orphan();
    }
}
