// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Configuration;

namespace Content.Shared.DeadSpace.Barks;

[CVarDefs]
public sealed class BarkCVars
{
    /// <summary>
    /// Whether characters babble when they talk. For those who hear it, it replaces the single speech sound.
    /// </summary>
    public static readonly CVarDef<bool> Enabled =
        CVarDef.Create("barks.enabled", true, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Whether this player hears babble at all. Those who do not get the single speech sound instead, as before.
    /// The server reads it to decide which of the two to send.
    /// </summary>
    public static readonly CVarDef<bool> Hear =
        CVarDef.Create("barks.hear", true, CVar.ARCHIVE | CVar.CLIENT | CVar.REPLICATED);

    /// <summary>
    /// How loud other characters' babble is for this player.
    /// </summary>
    public static readonly CVarDef<float> Volume =
        CVarDef.Create("barks.volume", 0.6f, CVar.CLIENTONLY | CVar.ARCHIVE);
}
