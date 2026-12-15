// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Administration;
using Content.Server.GameTicking;
using Content.Server.Station.Systems;
using Content.Shared.Administration;
using Content.Shared.DeadSpace.Gizmo.Components;
using Robust.Shared.Audio;
using Robust.Shared.Console;

namespace Content.Server.DeadSpace.Gizmo;

[AdminCommand(AdminFlags.Fun)]
public sealed class GizmoMalfunctionCommand : IConsoleCommand
{
    [Dependency] private readonly IEntityManager _entities = default!;

    public string Command => "gizmomalfunction";
    public string Description => "Вызывает сбой оборудования.";
    public string Help => "Usage: gizmomalfunction [count]\nБез числа запускает событие MachineMalfunctionEvent по формуле. С числом ломает столько машин на гриде, где стоит игрок, или на самой большой станции.";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length == 0)
        {
            _entities.System<GameTicker>().StartGameRule("MachineMalfunctionEvent");
            shell.WriteLine("Событие MachineMalfunctionEvent запущено.");
            return;
        }

        if (!int.TryParse(args[0], out var count) || count <= 0)
        {
            shell.WriteError("Число должно быть больше нуля.");
            return;
        }

        EntityUid? grid = null;
        if (shell.Player?.AttachedEntity is { } player)
            grid = _entities.GetComponent<TransformComponent>(player).GridUid;

        if (grid == null)
        {
            var stations = _entities.System<StationSystem>();
            foreach (var station in stations.GetStations())
            {
                grid = stations.GetLargestGrid(station);
                if (grid != null)
                    break;
            }
        }

        if (grid == null)
        {
            shell.WriteError("Грид не найден.");
            return;
        }

        var broken = _entities.System<MachineMalfunctionRule>().BreakOnGrid(grid.Value, count, new SoundCollectionSpecifier("sparks"));
        shell.WriteLine($"Сломано машин: {broken}.");
    }
}

[AdminCommand(AdminFlags.Fun)]
public sealed class GizmoInfectCommand : IConsoleCommand
{
    [Dependency] private readonly IEntityManager _entities = default!;

    public string Command => "gizmoinfect";
    public string Description => "Заражает машину вирусом.";
    public string Help => "Usage: gizmoinfect <uid> <spider|glitch|adware>";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length < 2 || !NetEntity.TryParse(args[0], out var net) || !_entities.TryGetEntity(net, out var target))
        {
            shell.WriteError(Help);
            return;
        }

        GizmoDiskKind? kind = args[1].ToLowerInvariant() switch
        {
            "spider" => GizmoDiskKind.VirusSpider,
            "glitch" => GizmoDiskKind.VirusGlitch,
            "adware" => GizmoDiskKind.VirusAdware,
            _ => null,
        };

        if (kind == null)
        {
            shell.WriteError(Help);
            return;
        }

        var system = _entities.System<GizmoVirusSystem>();
        _entities.RemoveComponent<GizmoVirusImmuneComponent>(target.Value);
        shell.WriteLine(system.Infect(target.Value, kind.Value) ? "Заражено." : "Эта сущность не заражается.");
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length == 2
            ? CompletionResult.FromOptions(new[] { "spider", "glitch", "adware" })
            : CompletionResult.Empty;
    }
}

[AdminCommand(AdminFlags.Fun)]
public sealed class GizmoCureCommand : IConsoleCommand
{
    [Dependency] private readonly IEntityManager _entities = default!;

    public string Command => "gizmocure";
    public string Description => "Убирает вирус с машины.";
    public string Help => "Usage: gizmocure <uid>";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length < 1 || !NetEntity.TryParse(args[0], out var net) || !_entities.TryGetEntity(net, out var target))
        {
            shell.WriteError(Help);
            return;
        }

        shell.WriteLine(_entities.System<GizmoVirusSystem>().Cure(target.Value) ? "Вылечено." : "Вируса не было.");
    }
}
