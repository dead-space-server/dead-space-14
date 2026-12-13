// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Administration;
using Content.Server.Administration.Managers;
using Content.Server.Database;
using Content.Shared.Administration;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Robust.Shared.Configuration;
using Robust.Shared.Console;
using Robust.Shared.Log;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.Administration.LinkedBan;

/// <summary>
/// Finds the accounts linked to an offender through shared addresses or hardware ids in the connection log, shows them
/// with what links each one, and bans the whole group in one ban once the admin confirms. Addresses are only used to find
/// the links, never banned: too many innocent players share one.
/// </summary>
[AdminCommand(AdminFlags.MassBan)]
public sealed partial class LinkedBanCommand : IConsoleCommand
{
    private const int DefaultDays = 30;
    private const int MaxDays = 365;
    private const int MaxAccounts = 100;
    private static readonly TimeSpan ConfirmFor = TimeSpan.FromMinutes(10);

    [Dependency] private IBanManager _bans = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IServerDbManager _db = default!;

    /// <summary>The last search of each admin (the server console as an empty id), waiting for confirmation.</summary>
    private readonly Dictionary<Guid, (string Code, LinkedAccounts Found, TimeSpan Expires)> _pending = new();

    public string Command => "linkedban";
    public string Description => "Находит связанные по IP/HWID аккаунты и банит всю группу после подтверждения.";

    public string Help =>
        "linkedban find <ник|id> [дней=30, до 365] — показать связанные аккаунты\n" +
        "linkedban confirm <код> <причина> [минуты=0] — забанить найденную группу (0 — навсегда)\n" +
        "linkedban mark <ID бана> — пометить проверенный старый каскадный бан\n" +
        "linkedban unmark <ID бана> — снять метку каскадного бана";

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var admin = shell.Player?.UserId.UserId ?? Guid.Empty;

        if (args.Length >= 2 && args[0] == "find")
        {
            var days = DefaultDays;
            if (args.Length >= 3 && (!int.TryParse(args[2], out days) || days <= 0 || days > MaxDays))
            {
                shell.WriteError(Help);
                return;
            }

            var located = await _locator.LookupIdByNameOrIdAsync(args[1]);
            if (located == null)
            {
                shell.WriteError($"Игрок {args[1]} не найден.");
                return;
            }

            var found = await _db.GetLinkedAccountsAsync(located.UserId, DateTime.UtcNow.AddDays(-days), MaxAccounts);
            shell.WriteLine($"Связанные с {located.Username} за {days} дн.: {found.Accounts.Count} акк., HWID: {found.Hwids.Count}");
            foreach (var account in found.Accounts)
            {
                shell.WriteLine($"  {account.UserName} ({account.UserId}) — {account.Via ?? "исходный аккаунт"}");
            }

            if (found.Truncated)
                shell.WriteLine($"Показаны первые {MaxAccounts}: связей больше. Сузьте период.");

            var code = _random.Next(1000, 10000).ToString();
            _pending[admin] = (code, found, _timing.RealTime + ConfirmFor);
            shell.WriteLine("Проверьте список: совпадение по IP бывает у семьи, общежития или мобильного интернета.");
            shell.WriteLine($"Забанить всех: linkedban confirm {code} <причина> [минуты]");
            return;
        }

        if (args.Length >= 3 && args[0] == "confirm")
        {
            uint minutes = 0;
            if (args.Length >= 4 && !uint.TryParse(args[3], out minutes))
            {
                shell.WriteError(Help);
                return;
            }

            if (!_pending.TryGetValue(admin, out var pending) || pending.Code != args[1] ||
                _timing.RealTime > pending.Expires)
            {
                shell.WriteError("Код не подходит или устарел. Повторите linkedban find.");
                return;
            }

            _pending.Remove(admin);

            if (!Enum.TryParse(_cfg.GetCVar(CCVars.ServerBanDefaultSeverity), out NoteSeverity severity))
                severity = NoteSeverity.High;

            var ban = new CreateServerBanInfo(args[2]).WithLinkedBanExemption();
            ban.WithBanningAdmin(shell.Player?.UserId);
            foreach (var account in pending.Found.Accounts)
            {
                ban.AddUser(new(account.UserId), account.UserName);
            }

            foreach (var hwid in pending.Found.Hwids)
            {
                ban.AddHWId(hwid);
            }

            if (minutes > 0)
                ban.WithMinutes(minutes);

            ban.WithSeverity(severity);
            _bans.CreateServerBan(ban);
            shell.WriteLine($"Каскадный бан оформлен для группы из {pending.Found.Accounts.Count} аккаунтов и {pending.Found.Hwids.Count} HWID. Учитываются исключения в карточках игроков.");
            return;
        }

        if (args.Length == 2 && args[0] is "mark" or "unmark" && int.TryParse(args[1], out var banId) && banId > 0)
        {
            var marked = args[0] == "mark";
            if (!await _db.SetLegacyLinkedBan(banId, marked))
            {
                shell.WriteError($"Бан №{banId} не найден или не подходит: ожидается серверный бан нескольких аккаунтов без бана по IP.");
                return;
            }

            Logger.InfoS(BanManager.SawmillId, $"{shell.Player?.Name ?? "server console"} set the linked ban flag on ban #{banId} to {marked}");
            shell.WriteLine(marked ? $"Бан №{banId} помечен как каскадный." : $"С бана №{banId} снята метка каскадного бана.");
            return;
        }

        shell.WriteError(Help);
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length == 1
            ? CompletionResult.FromHintOptions(new[] { "find", "confirm", "mark", "unmark" }, "find | confirm | mark | unmark")
            : CompletionResult.Empty;
    }
}
