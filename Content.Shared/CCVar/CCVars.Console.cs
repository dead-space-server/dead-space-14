using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    //DS-14 start
#if DEBUG && !FULL_RELEASE
    private const bool LoginLocalDefault = true;
#else
    private const bool LoginLocalDefault = false;
#endif

    public static readonly CVarDef<bool> ConsoleLoginLocal =
        CVarDef.Create("console.loginlocal", LoginLocalDefault, CVar.ARCHIVE | CVar.SERVERONLY);
    //DS-14 end

    /// <summary>
    ///     Automatically grant host access to this authenticated account UUID.
    /// </summary>
    public static readonly CVarDef<string> ConsoleLoginHostUser =
        CVarDef.Create("console.login_host_user", "", CVar.ARCHIVE | CVar.SERVERONLY);
}
