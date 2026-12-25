// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Administration;
using Content.Shared.Administration;
using Content.Shared.DeadSpace.Vampire;
using Robust.Shared.Console;

namespace Content.Server.DeadSpace.Vampire;

[AdminCommand(AdminFlags.Admin)]
public sealed partial class VampireAdminCommand : LocalizedCommands
{
    [Dependency] private IEntityManager _entities = default!;

    public override string Command => "vampire";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length is < 2 or > 3)
        {
            shell.WriteError(Help);
            return;
        }

        var system = _entities.System<VampireSystem>();
        if (args[0].Equals("testmind", StringComparison.OrdinalIgnoreCase))
        {
            if (!NetEntity.TryParse(args[1], out var bodyNet) ||
                !_entities.TryGetEntity(bodyNet, out var body) || body is not { } bodyUid ||
                !system.TryAddAdminTestMind(bodyUid, args.Length == 3 ? args[2] : null))
                shell.WriteError(Loc.GetString("vampire-admin-testmind-invalid"));
            else
                shell.WriteLine(Loc.GetString("vampire-admin-testmind-added"));
            return;
        }

        var target = shell.Player?.AttachedEntity;
        if (args.Length == 3)
        {
            if (!NetEntity.TryParse(args[2], out var net) || !_entities.TryGetEntity(net, out target))
            {
                shell.WriteError(Loc.GetString("vampire-admin-target-invalid"));
                return;
            }
        }

        if (target is not { } uid || !_entities.TryGetComponent<VampireComponent>(uid, out var component))
        {
            shell.WriteError(Loc.GetString("vampire-admin-target-required"));
            return;
        }

        var vampire = (uid, component);
        switch (args[0].ToLowerInvariant())
        {
            case "clan":
                if (!Enum.TryParse<VampireClan>(args[1], ignoreCase: true, out var clan) || !Enum.IsDefined(clan))
                    shell.WriteError(Loc.GetString("vampire-admin-clan-invalid"));
                else if (!system.TrySetAdminClan(vampire, clan, out var error))
                    shell.WriteError(error ?? Help);
                else
                    shell.WriteLine(Loc.GetString("vampire-admin-clan-set", ("clan", Loc.GetString(component.Profile.Name))));
                break;
            case "blood":
            case "insight":
                if (component.Profile == null)
                {
                    shell.WriteError(Loc.GetString("vampire-admin-clan-required"));
                    break;
                }
                if (!int.TryParse(args[1], out var amount))
                {
                    shell.WriteError(Loc.GetString("vampire-admin-amount-invalid"));
                    break;
                }

                if (args[0].Equals("blood", StringComparison.OrdinalIgnoreCase))
                {
                    system.AddAdminBlood(vampire, amount);
                    shell.WriteLine(Loc.GetString("vampire-admin-blood-set",
                        ("blood", component.Blood), ("maximum", component.BloodCapacity)));
                }
                else
                {
                    system.AddAdminInsight(vampire, amount);
                    shell.WriteLine(Loc.GetString("vampire-admin-insight-set", ("insight", component.Insight)));
                }
                break;
            case "recovery" when args[1] == "0":
                system.ClearAdminEmbraceRecovery(vampire);
                shell.WriteLine(Loc.GetString("vampire-admin-recovery-cleared"));
                break;
            default:
                shell.WriteError(Help);
                break;
        }
    }
}
