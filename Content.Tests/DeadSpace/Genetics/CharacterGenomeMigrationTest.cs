// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NUnit.Framework;

namespace Content.Tests.DeadSpace.Genetics;

[TestFixture]
public sealed class CharacterGenomeMigrationTest
{
    [TestCase(false)]
    [TestCase(true)]
    public void BothProvidersExposeGenomeModelAndReversibleMigration(bool postgres)
    {
        using ServerDbContext db = postgres
            ? new PostgresServerDbContext(new DbContextOptionsBuilder<PostgresServerDbContext>().UseNpgsql().Options)
            : new SqliteServerDbContext(new DbContextOptionsBuilder<SqliteServerDbContext>().UseSqlite("Data Source=:memory:").Options);
        const string current = "20261209203000_CharacterGenome";
        var previous = postgres ? "20261201183000_Barks" : "20261201182900_Barks";
        var assembly = db.GetService<IMigrationsAssembly>();
        var migration = assembly.CreateMigration(assembly.Migrations[current], db.Database.ProviderName!);
        var profile = migration.TargetModel.FindEntityType(typeof(Profile).FullName!);
        Assert.That(profile, Is.Not.Null);
        Assert.That(profile!.FindProperty(nameof(Profile.GenomeKey))!.IsNullable, Is.True);
        Assert.That(profile.FindProperty(nameof(Profile.BodyHeight)), Is.Not.Null);
        Assert.That(profile.FindProperty(nameof(Profile.BodyBuild)), Is.Not.Null);

        var migrator = db.GetService<IMigrator>();
        var upgrade = migrator.GenerateScript(previous, current);
        var rollback = migrator.GenerateScript(current, previous);
        foreach (var column in new[] { "genome_key", "body_height", "body_build" })
        {
            Assert.That(upgrade, Does.Contain(column));
            if (postgres)
                Assert.That(rollback, Does.Contain(column));
            else
                Assert.That(rollback, Does.Not.Contain(column));
        }
        Assert.That(rollback, Does.Contain("profile"));
    }
}
