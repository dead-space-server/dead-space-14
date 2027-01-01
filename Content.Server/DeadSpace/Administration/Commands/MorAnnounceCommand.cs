// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Administration;
using Content.Server.DeadSpace.TheCircle.Mor;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server.DeadSpace.Administration.Commands;

/// <summary>Plays the announcement of the Mor's falling pod without the pod itself.</summary>
[AdminCommand(AdminFlags.Fun)]
public sealed partial class MorAnnounceCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entities = default!;

    public string Command => "morannounce";
    public string Description => "Проиграть объявление о падении капсулы Мора, без самой капсулы.";
    public string Help => "morannounce - только себе\nmorannounce all - всем на станции";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var all = args.Length == 1 && args[0] == "all";
        if (args.Length > 0 && !all || !all && shell.Player == null)
        {
            shell.WriteError(Help);
            return;
        }

        if (!_entities.System<MorDropPodSystem>().TestAnnouncement(all ? null : shell.Player))
            shell.WriteError("Нет станции, которой можно сделать объявление.");
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length == 1 ? CompletionResult.FromHintOptions(["all"], "всем на станции") : CompletionResult.Empty;
    }
}
