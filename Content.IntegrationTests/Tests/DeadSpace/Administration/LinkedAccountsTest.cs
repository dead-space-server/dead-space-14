// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Collections.Immutable;
using System.Linq;
using System.Net;
using Content.Server.Database;
using Content.Shared.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Robust.Shared.Configuration;
using Robust.Shared.Log;
using Robust.Shared.Network;

namespace Content.IntegrationTests.Tests.DeadSpace.Administration;

[TestFixture]
public sealed class LinkedAccountsTest
{
    [Test]
    public async Task FollowsSharedAddressesAndHardwareIds()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var cfg = server.ResolveDependency<IConfigurationManager>();
        var log = server.ResolveDependency<ILogManager>().GetSawmill("db.ops");
        var builder = new DbContextOptionsBuilder<SqliteServerDbContext>();
        var conn = new SqliteConnection("Data Source=:memory:");
        conn.Open();
        builder.UseSqlite(conn);
        var db = new ServerDbSqlite(() => builder.Options, true, cfg, true, log);

        var a = new NetUserId(Guid.NewGuid());
        var b = new NetUserId(Guid.NewGuid());
        var c = new NetUserId(Guid.NewGuid());
        var stranger = new NetUserId(Guid.NewGuid());
        var hwid = new ImmutableTypedHwid(ImmutableArray.Create<byte>(1, 2, 3), HwidType.Modern);
        var otherHwid = new ImmutableTypedHwid(ImmutableArray.Create<byte>(9, 9, 9), HwidType.Modern);

        // a and b share an address; b and c share a hardware id; the stranger shares nothing.
        await db.AddConnectionLogAsync(a, "a", IPAddress.Parse("10.0.0.1"), null, 1f, null, 0);
        await db.AddConnectionLogAsync(b, "b", IPAddress.Parse("10.0.0.1"), hwid, 1f, null, 0);
        await db.AddConnectionLogAsync(c, "c", IPAddress.Parse("10.0.0.2"), hwid, 1f, null, 0);
        await db.AddConnectionLogAsync(stranger, "s", IPAddress.Parse("10.0.0.3"), otherHwid, 1f, null, 0);

        var found = await db.GetLinkedAccountsAsync(a, DateTime.UtcNow.AddDays(-1), 100, default);
        var ids = found.Accounts.Select(account => account.UserId).ToHashSet();

        Assert.That(ids, Is.EquivalentTo(new[] { a.UserId, b.UserId, c.UserId }));
        Assert.That(found.Hwids, Has.Count.EqualTo(1));
        Assert.That(found.Truncated, Is.False);

        var limited = await db.GetLinkedAccountsAsync(a, DateTime.UtcNow.AddDays(-1), 2, default);
        Assert.That(limited.Accounts, Has.Count.EqualTo(2));
        Assert.That(limited.Truncated, Is.True);

        await pair.CleanReturnAsync();
    }
}
