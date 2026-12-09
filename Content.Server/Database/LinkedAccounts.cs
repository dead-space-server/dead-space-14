// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Database;

namespace Content.Server.Database;

/// <summary>
/// An account found through the connection log, with what linked it (null for the one the search started from).
/// </summary>
public sealed record LinkedAccount(Guid UserId, string UserName, string? Via);

/// <summary>
/// Accounts linked through shared addresses or hardware ids, the hardware ids they used, and whether the search hit its
/// limit before it ran out of links.
/// </summary>
public sealed record LinkedAccounts(List<LinkedAccount> Accounts, List<ImmutableTypedHwid> Hwids, bool Truncated);
