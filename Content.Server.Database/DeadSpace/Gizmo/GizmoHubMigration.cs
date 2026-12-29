// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Content.Server.Database.DeadSpace.Gizmo;

[DbContext(typeof(SqliteServerDbContext))]
[Migration("20261229190500_GizmoHub")]
public sealed class SqliteGizmoHub : GizmoHubMigration
{
}

[DbContext(typeof(PostgresServerDbContext))]
[Migration("20261229190500_GizmoHub")]
public sealed class PostgresGizmoHub : GizmoHubMigration
{
}

public abstract class GizmoHubMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE gizmo_hub (
                id TEXT PRIMARY KEY NOT NULL,
                owner_id TEXT NOT NULL,
                slot INTEGER NOT NULL CHECK (slot >= 0 AND slot < 16),
                author TEXT NOT NULL,
                title TEXT NOT NULL,
                title_key TEXT NOT NULL,
                description TEXT NOT NULL,
                search_key TEXT NOT NULL,
                kinds TEXT NOT NULL,
                file_names TEXT NOT NULL,
                published INTEGER NOT NULL DEFAULT 0,
                revision INTEGER NOT NULL,
                updated BIGINT NOT NULL,
                files INTEGER NOT NULL,
                body TEXT NOT NULL,
                UNIQUE (owner_id, slot),
                UNIQUE (owner_id, title_key)
            );
            CREATE INDEX gizmo_hub_browse ON gizmo_hub (published, updated);
            CREATE TABLE gizmo_hub_like (
                repo TEXT NOT NULL REFERENCES gizmo_hub(id) ON DELETE CASCADE,
                voter TEXT NOT NULL,
                PRIMARY KEY (repo, voter)
            );
            CREATE INDEX gizmo_hub_favorites ON gizmo_hub_like (voter);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("gizmo_hub_like");
        migrationBuilder.DropTable("gizmo_hub");
    }
}

[DbContext(typeof(SqliteServerDbContext))]
[Migration("20261230103000_GizmoNuggets")]
public sealed class SqliteGizmoNuggets : GizmoNuggetsMigration
{
}

[DbContext(typeof(PostgresServerDbContext))]
[Migration("20261230103000_GizmoNuggets")]
public sealed class PostgresGizmoNuggets : GizmoNuggetsMigration
{
}

public abstract class GizmoNuggetsMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE gizmo_hub_packages (
                owner_id TEXT PRIMARY KEY NOT NULL,
                revision INTEGER NOT NULL,
                body TEXT NOT NULL
            );
            CREATE INDEX gizmo_hub_author ON gizmo_hub (author, title_key);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex("gizmo_hub_author", "gizmo_hub");
        migrationBuilder.DropTable("gizmo_hub_packages");
    }
}

[DbContext(typeof(SqliteServerDbContext))]
[Migration("20261230121500_GizmoIssues")]
public sealed class SqliteGizmoIssues : GizmoIssuesMigration
{
}

[DbContext(typeof(PostgresServerDbContext))]
[Migration("20261230121500_GizmoIssues")]
public sealed class PostgresGizmoIssues : GizmoIssuesMigration
{
}

public abstract class GizmoIssuesMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE gizmo_hub_issue (
                repo TEXT NOT NULL REFERENCES gizmo_hub(id) ON DELETE CASCADE,
                number INTEGER NOT NULL CHECK (number BETWEEN 1 AND 128),
                author_id TEXT NOT NULL,
                author TEXT NOT NULL,
                title TEXT NOT NULL,
                body TEXT NOT NULL,
                state TEXT NOT NULL CHECK (state IN ('open','closed','rejected')),
                revision INTEGER NOT NULL,
                PRIMARY KEY (repo, number)
            );
            CREATE INDEX gizmo_hub_issue_state ON gizmo_hub_issue (repo, state, author_id);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("gizmo_hub_issue");
    }
}

[DbContext(typeof(SqliteServerDbContext))]
[Migration("20261230134500_GizmoMapIndex")]
public sealed class SqliteGizmoMapIndex : GizmoMapIndexMigration
{
}

[DbContext(typeof(PostgresServerDbContext))]
[Migration("20261230134500_GizmoMapIndex")]
public sealed class PostgresGizmoMapIndex : GizmoMapIndexMigration
{
}

public abstract class GizmoMapIndexMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE gizmo_hub_maps (
                map_id TEXT PRIMARY KEY NOT NULL,
                digest TEXT NOT NULL,
                points TEXT NOT NULL
            )
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("gizmo_hub_maps");
    }
}
