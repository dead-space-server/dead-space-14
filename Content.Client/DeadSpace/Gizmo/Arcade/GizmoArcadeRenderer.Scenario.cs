// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT


namespace Content.Client.DeadSpace.Gizmo.Arcade;

public sealed partial class GizmoArcadeRenderer
{
    private bool Gone(int i) => (_frame.Removed[i / 8] & (1 << (i % 8))) != 0;

    private static string Pose(byte state) => state switch { 5 => "use", 1 => "walk", 2 => "fire", 4 => "dead", _ => "idle" };

    private string Animated(int id, string pose, string fallback)
    {
        if (Level.Scenario is not { } scene || !scene.Animations.TryGetValue((id, pose), out var frames))
            return fallback;
        return frames[(_frame.Tick / 2) % frames.Length];
    }

    private void ShadeScene()
    {
        if (_frame.Scenario is not { } s || Level.Scenario is not { } scene)
            return;
        var light = s.Light;
        for (var i = 0; i < scene.Zones.Count; i++)
        {
            if (scene.Zones[i].Contains(_player))
                light = Math.Min(light, s.Zones[i]);
        }
        var ambient = Math.Max(0.055f, light / 100f);
        if (s.Lamps is { Length: > 0 } power && power.Length == scene.Lamps.Count && Array.Exists(power, p => p > 0))
        {
            Illuminate(scene, s, ambient);
            return;
        }
        if (light >= 100)
            return;
        for (var y = 0; y < Height; y++)
        for (var x = 0; x < Width; x++)
        {
            var index = y * Width + x;
            var scale = ambient;
            if (s.Torch)
            {
                var dx = (x - Width * 0.5f) / Height;
                var dy = y / (float) Height - 0.5f;
                scale = Math.Max(scale, 1.1f - 5 * (dx * dx + dy * dy));
            }
            _pixels[index] = Shade(_pixels[index], scale);
        }
    }
}
