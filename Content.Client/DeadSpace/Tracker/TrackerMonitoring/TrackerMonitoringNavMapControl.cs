using Robust.Shared.Timing;
using Robust.Shared.Map;
using Robust.Shared.Physics.Components;
using Content.Client.Pinpointer.UI;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;
using System.Numerics;
using System.Linq;

namespace Content.Client.DeadSpace.Tracker.TrackerMonitoring;

public sealed partial class TrackerMonitoringNavMapControl : NavMapControl
{
    public NetEntity? Focus;
    public Dictionary<NetEntity, string> LocalizedNames = new();
    private readonly SharedTransformSystem _transformSystem;
    private TransformComponent? _xform;
    private PhysicsComponent? _physics;
    private Label _trackedEntityLabel;
    private PanelContainer _trackedEntityPanel;

    public Dictionary<NetEntity, Pulse> PulsingBlips = new();
    private const float PulseDuration = 1f;
    private const float PulseStartRadius = 5f;
    private const float PulseMaxRadius = 35f;
    public TrackerMonitoringNavMapControl() : base()
    {
        _transformSystem = EntManager.System<SharedTransformSystem>();

        WallColor = new Color(0, 65, 190);
        TileColor = new(71, 42, 72);
        BackgroundColor = Color.FromSrgb(TileColor.WithAlpha(BackgroundOpacity));

        _trackedEntityLabel = new Label
        {
            Margin = new Thickness(10f, 8f),
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
            Modulate = Color.White,
        };

        _trackedEntityPanel = new PanelContainer
        {
            PanelOverride = new StyleBoxFlat
            {
                BackgroundColor = BackgroundColor,
            },

            Margin = new Thickness(0, 50f),
            HorizontalAlignment = HAlignment.Left,
            VerticalAlignment = VAlignment.Bottom,
            Visible = false,
        };

        _trackedEntityPanel.AddChild(_trackedEntityLabel);
        this.AddChild(_trackedEntityPanel);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        PulsingBlips = PulsingBlips.Where(pulse => pulse.Value.PulseActive).ToDictionary();

        if (Focus == null)
        {
            _trackedEntityLabel.Text = string.Empty;
            _trackedEntityPanel.Visible = false;

            return;
        }

        foreach ((var netEntity, var blip) in TrackedEntities)
        {
            if (netEntity != Focus)
                continue;

            if (!LocalizedNames.TryGetValue(netEntity, out var name))
                name = Loc.GetString("navmap-unknown-entity");

            var message = name + "\n" + Loc.GetString("navmap-location",
                ("x", MathF.Round(blip.Coordinates.X)),
                ("y", MathF.Round(blip.Coordinates.Y)));

            _trackedEntityLabel.Text = message;
            _trackedEntityPanel.Visible = true;

            return;
        }

        _trackedEntityLabel.Text = string.Empty;
        _trackedEntityPanel.Visible = false;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        EntManager.TryGetComponent(MapUid, out _xform);
        EntManager.TryGetComponent(MapUid, out _physics);

        if (_xform == null)
            return;

        var offset = Offset;
        if (_physics != null)
            offset += _physics.LocalCenter;

        var delta = (float)Timing.RealFrameTime.TotalSeconds;

        foreach (var pulse in PulsingBlips.Values)
        {
            var blip = pulse.Blip;

            if (blip.Texture == null)
                continue;

            if (!pulse.PulseActive)
                return;

            var mapPos = _transformSystem.ToMapCoordinates(blip.Coordinates);

            if (mapPos.MapId == MapId.Nullspace)
                return;

            pulse.PulseProgress += delta / PulseDuration;

            if (pulse.PulseProgress >= 1f)
            {
                pulse.PulseActive = false;
            }
            else
            {

                var position = Vector2.Transform(mapPos.Position, _transformSystem.GetInvWorldMatrix(_xform)) - offset;
                position = ScalePosition(new Vector2(position.X, -position.Y));
                var phase = pulse.PulseProgress;
                var radius = PulseStartRadius + phase * (PulseMaxRadius - PulseStartRadius);
                var alpha = 1f - phase;
                var ringColor = new Color(blip.Color.R, blip.Color.G, blip.Color.B, alpha * 0.85f);

                handle.DrawCircle(position, radius, ringColor, false);
            }
        }
    }
}

public sealed class Pulse
{
    public NavMapBlip Blip;

    public float PulseProgress = 0;
    public bool PulseActive = true;

    public Pulse(NavMapBlip blip)
    {
        Blip = blip;
    }
}