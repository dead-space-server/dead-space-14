// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Robust.Shared.Configuration;

namespace Content.Shared.DeadSpace.Gizmo;

[CVarDefs]
public sealed class GizmoCVars
{
    public static readonly CVarDef<int> TtsCooldown =
        CVarDef.Create("deadspace.gizmo.tts_cooldown", 5, CVar.SERVERONLY | CVar.ARCHIVE);

    public static readonly CVarDef<int> TtsMaxChars =
        CVarDef.Create("deadspace.gizmo.tts_max_chars", 100, CVar.SERVERONLY | CVar.ARCHIVE);

    public static readonly CVarDef<int> TtsMaxConcurrent =
        CVarDef.Create("deadspace.gizmo.tts_max_concurrent", 2, CVar.SERVERONLY | CVar.ARCHIVE);

    public static readonly CVarDef<string> TerminalTheme =
        CVarDef.Create("deadspace.gizmo.terminal_theme", "", CVar.CLIENTONLY | CVar.ARCHIVE);
}
