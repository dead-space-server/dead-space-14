// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Server.Player;
using Robust.Shared.Console;

namespace Content.Server.DeadSpace.FrameProbe;

/// <summary>
/// Requests a viewport frame from a player. Either flag is enough.
/// </summary>
[AdminCommand(AdminFlags.Ban)]
[AdminCommand(AdminFlags.Moderator)]
public sealed partial class FrameProbeCommand : IConsoleCommand
{
    [Dependency] private IEntitySystemManager _systems = default!;
    [Dependency] private IPlayerManager _players = default!;

    public string Command => "frameprobe";
    public string Description => "Замер кадра игрока.";
    public string Help => "Использование: frameprobe <ник>";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (shell.Player is not { } admin)
        {
            shell.WriteError("Команду можно выполнить только из игры.");
            return;
        }

        if (args.Length != 1)
        {
            shell.WriteError(Help);
            return;
        }

        if (!_players.TryGetSessionByUsername(args[0], out var target))
        {
            shell.WriteError($"Игрок {args[0]} не найден.");
            return;
        }

        if (!_systems.GetEntitySystem<FrameProbeServerSystem>().TryRequest(admin, target, out var error))
        {
            shell.WriteError(error);
            return;
        }

        shell.WriteLine($"Замер кадра игрока {target.Name} запрошен.");
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length == 1
            ? CompletionResult.FromHintOptions(_players.Sessions.Select(s => s.Name).Order(),
                "<ник>")
            : CompletionResult.Empty;
    }
}
