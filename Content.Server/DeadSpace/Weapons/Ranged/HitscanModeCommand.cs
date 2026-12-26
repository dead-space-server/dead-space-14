// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Administration;
using Content.Shared.Administration;
using Content.Shared.DeadSpace.CCCCVars;
using Robust.Shared.Configuration;
using Robust.Shared.Console;

namespace Content.Server.DeadSpace.Weapons.Ranged;

/// <summary>Switches <see cref="CCCCVars.HitscanNewMode"/>. Without an argument shows the current mode.</summary>
[AdminCommand(AdminFlags.Debug)]
public sealed partial class HitscanModeCommand : LocalizedCommands
{
    [Dependency] private IConfigurationManager _cfg = default!;

    public override string Command => "hitscanmode";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        switch (args)
        {
            case []:
                break;
            case ["new"]:
                _cfg.SetCVar(CCCCVars.HitscanNewMode, true);
                break;
            case ["old"]:
                _cfg.SetCVar(CCCCVars.HitscanNewMode, false);
                break;
            default:
                shell.WriteError(Help);
                return;
        }

        shell.WriteLine(Loc.GetString(_cfg.GetCVar(CCCCVars.HitscanNewMode) ? "cmd-hitscanmode-new" : "cmd-hitscanmode-old"));
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length == 1 ? CompletionResult.FromOptions(new[] { "new", "old" }) : CompletionResult.Empty;
    }
}
