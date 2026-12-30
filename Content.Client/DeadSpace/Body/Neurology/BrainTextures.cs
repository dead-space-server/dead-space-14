// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Body.Neurology;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.IoC;
using Robust.Shared.Maths;

namespace Content.Client.DeadSpace.Body.Neurology;

public static class BrainTextures
{
    public static readonly UIBox2 FaultRegion = new(8, 4, 24, 28);
    public static Texture Fault => IoCManager.Resolve<IResourceCache>()
        .GetResource<RSIResource>("/Textures/Interface/Misc/ai_hud.rsi").RSI["electrified_ai"]
        .GetFrame(RsiDirection.South, 3);

    public static Texture Plate(BrainShape shape, string palette) =>
        Read(BrainSheet(shape), palette.Length == 0 ? "base" : palette.ToLowerInvariant());

    public static Texture Zone(BrainShape shape, int i) => Read(BrainSheet(shape), $"zone-{i}");
    public static Texture Frame(string name) => Read("frames", name);
    public static Texture Mark(string name) => Read("marks", name);

    private static string BrainSheet(BrainShape shape) => $"brains/{shape.ToString().ToLowerInvariant()}";

    private static Texture Read(string sheet, string state) => IoCManager.Resolve<IResourceCache>()
        .GetResource<RSIResource>($"/Textures/_DeadSpace/Neurology/{sheet}.rsi").RSI[state]
        .GetFrame(RsiDirection.South, 0);
}
