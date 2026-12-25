// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Gizmo.Components;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed class SolderGaugeControl : Control
{
    private readonly Font _font;
    private string? _key;
    private float _elapsed;
    private float? _feed;
    private string _status = "gizmo-solder-info";
    public event Action<SolderStep, string>? Step;

    public SolderGaugeControl()
    {
        var cache = IoCManager.Resolve<IResourceCache>();
        _font = new VectorFont(cache.GetResource<FontResource>("/EngineFonts/NotoSans/NotoSans-Regular.ttf"), 11);
        MinSize = new Vector2(160, 92);
    }

    public void Begin(string key)
    {
        Lift();
        _key = key;
        _elapsed = 0;
        _feed = null;
        Step?.Invoke(SolderStep.Heat, key);
    }

    public void Feed()
    {
        if (_key == null || _feed != null)
            return;
        _feed = _elapsed;
        Step?.Invoke(SolderStep.Feed, _key);
    }

    public void Lift()
    {
        if (_key == null)
            return;
        var key = _key;
        _key = null;
        var quality = GizmoSolder.Quality(key, _feed ?? 0, _elapsed - (_feed ?? 0));
        _status = _feed == null || _elapsed - _feed < 0.08f ? "gizmo-solder-info"
            : quality >= 0.85f ? "gizmo-solder-perfect" : quality >= 0.6f ? "gizmo-solder-good"
            : _feed < 0.48f * GizmoSolder.Mass(key) ? "gizmo-solder-cold" : "gizmo-solder-hot";
        Step?.Invoke(SolderStep.Lift, key);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        if (_key != null)
            _elapsed += args.DeltaSeconds;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);
        var heating = _feed == null;
        var t = heating ? _elapsed / GizmoSolder.Mass(_key ?? "") : _elapsed - _feed!.Value;
        var status = _key == null ? _status : heating ? "gizmo-solder-heat" : "gizmo-solder-feed";
        handle.DrawString(_font, new Vector2(2, 0), Loc.GetString(status), Color.White);
        var width = PixelSize.X - 8;
        var scale = width / (heating ? 1.6f : 0.8f);
        var at = _key == null ? 0 : Math.Clamp(t * scale, 0, width);
        handle.DrawRect(new UIBox2(2, 28, 4 + width, 48), Color.FromHex("#41232c"));
        handle.DrawRect(new UIBox2(2 + scale * (heating ? 0.48f : 0.22f), 28,
            2 + scale * (heating ? 0.85f : 0.54f), 48), Color.FromHex("#17885a"));
        handle.DrawRect(new UIBox2(2 + at, 24, 5 + at, 52), Color.White);
        handle.DrawString(_font, new Vector2(2, 56), _key ?? "", Color.LightGray);
    }
}
