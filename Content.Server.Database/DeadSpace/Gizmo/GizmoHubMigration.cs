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

[DbContext(typeof(SqliteServerDbContext))]
[Migration("20261230150000_GizmoHubImport")]
public sealed class SqliteGizmoHubImport : GizmoHubImportMigration
{
}

[DbContext(typeof(PostgresServerDbContext))]
[Migration("20261230150000_GizmoHubImport")]
public sealed class PostgresGizmoHubImport : GizmoHubImportMigration
{
}

public abstract class GizmoHubImportMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE gizmo_hub_import (
                owner_id TEXT NOT NULL,
                digest TEXT NOT NULL,
                PRIMARY KEY (owner_id, digest)
            )
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("gizmo_hub_import");
    }
}

[DbContext(typeof(SqliteServerDbContext))]
[Migration("20261230160000_GizmoHubStorage")]
public sealed class SqliteGizmoHubStorage : GizmoHubStorageMigration
{
    protected override bool Sqlite => true;
}

[DbContext(typeof(PostgresServerDbContext))]
[Migration("20261230160000_GizmoHubStorage")]
public sealed class PostgresGizmoHubStorage : GizmoHubStorageMigration
{
    protected override bool Sqlite => false;
}

public abstract class GizmoHubStorageMigration : Migration
{
    protected abstract bool Sqlite { get; }

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE gizmo_hub_next (
                id TEXT PRIMARY KEY NOT NULL,
                owner_id TEXT NOT NULL,
                author TEXT NOT NULL,
                title TEXT NOT NULL,
                title_key TEXT NOT NULL,
                description TEXT NOT NULL,
                search_key TEXT NOT NULL,
                kinds TEXT NOT NULL,
                published INTEGER NOT NULL DEFAULT 0,
                revision INTEGER NOT NULL,
                updated BIGINT NOT NULL,
                files INTEGER NOT NULL,
                UNIQUE (owner_id, title_key)
            );
            INSERT INTO gizmo_hub_next
                SELECT id,owner_id,author,title,title_key,description,search_key,kinds,published,revision,updated,files FROM gizmo_hub;
            CREATE TABLE gizmo_hub_like_next (
                repo TEXT NOT NULL REFERENCES gizmo_hub_next(id) ON DELETE CASCADE,
                voter TEXT NOT NULL,
                PRIMARY KEY (repo, voter)
            );
            INSERT INTO gizmo_hub_like_next SELECT repo,voter FROM gizmo_hub_like;
            CREATE TABLE gizmo_hub_issue_next (
                repo TEXT NOT NULL REFERENCES gizmo_hub_next(id) ON DELETE CASCADE,
                number INTEGER NOT NULL CHECK (number > 0),
                author_id TEXT NOT NULL,
                author TEXT NOT NULL,
                title TEXT NOT NULL,
                body TEXT NOT NULL,
                state TEXT NOT NULL CHECK (state IN ('open','closed','rejected')),
                revision INTEGER NOT NULL,
                PRIMARY KEY (repo, number)
            );
            INSERT INTO gizmo_hub_issue_next SELECT repo,number,author_id,author,title,body,state,revision FROM gizmo_hub_issue;
            CREATE TABLE gizmo_hub_content (
                id TEXT PRIMARY KEY NOT NULL,
                body TEXT NOT NULL
            );
            CREATE TABLE gizmo_hub_version (
                repo TEXT NOT NULL REFERENCES gizmo_hub_next(id) ON DELETE CASCADE,
                kind TEXT NOT NULL,
                name TEXT NOT NULL,
                name_key TEXT NOT NULL,
                revision INTEGER NOT NULL,
                size INTEGER NOT NULL,
                content_id TEXT NOT NULL REFERENCES gizmo_hub_content(id),
                head INTEGER NOT NULL,
                PRIMARY KEY (repo,kind,name,revision)
            );
            CREATE TABLE gizmo_hub_nugget (
                owner_id TEXT NOT NULL,
                name TEXT NOT NULL,
                body TEXT NOT NULL,
                PRIMARY KEY (owner_id,name)
            );
            """);

        migrationBuilder.Sql(Sqlite ? """
            INSERT INTO gizmo_hub_content
                SELECT r.id || '/' || x.key, x.value FROM gizmo_hub r, json_each(r.body) x;
            INSERT INTO gizmo_hub_version
                SELECT substr(id,1,32),json_extract(body,'$.Kind'),json_extract(body,'$.Name'),lower(json_extract(body,'$.Name')),
                    json_extract(body,'$.Revision'),length(json_extract(body,'$.Text'))+length(json_extract(body,'$.Panel')),id,
                    CASE WHEN row_number() OVER (PARTITION BY substr(id,1,32),json_extract(body,'$.Kind'),json_extract(body,'$.Name')
                        ORDER BY json_extract(body,'$.Revision') DESC)=1 THEN 1 ELSE 0 END
                FROM gizmo_hub_content;
            INSERT INTO gizmo_hub_nugget
                SELECT p.owner_id,json_extract(x.value,'$.Name'),x.value FROM gizmo_hub_packages p, json_each(p.body) x;
            """ : """
            INSERT INTO gizmo_hub_content
                SELECT r.id || '/' || x.n, x.item::text
                FROM gizmo_hub r CROSS JOIN LATERAL json_array_elements(r.body::json) WITH ORDINALITY AS x(item,n);
            INSERT INTO gizmo_hub_version
                SELECT substr(id,1,32),d->>'Kind',d->>'Name',lower(d->>'Name'),(d->>'Revision')::integer,
                    length(d->>'Text')+length(d->>'Panel'),id,
                    CASE WHEN row_number() OVER (PARTITION BY substr(id,1,32),d->>'Kind',d->>'Name'
                        ORDER BY (d->>'Revision')::integer DESC)=1 THEN 1 ELSE 0 END
                FROM (SELECT id,body::json AS d FROM gizmo_hub_content) v;
            INSERT INTO gizmo_hub_nugget
                SELECT p.owner_id,x.item->>'Name',x.item::text
                FROM gizmo_hub_packages p CROSS JOIN LATERAL json_array_elements(p.body::json) AS x(item);
            """);

        migrationBuilder.Sql("""
            DROP TABLE gizmo_hub_like;
            DROP TABLE gizmo_hub_issue;
            DROP TABLE gizmo_hub_packages;
            DROP TABLE gizmo_hub;
            ALTER TABLE gizmo_hub_next RENAME TO gizmo_hub;
            ALTER TABLE gizmo_hub_like_next RENAME TO gizmo_hub_like;
            ALTER TABLE gizmo_hub_issue_next RENAME TO gizmo_hub_issue;
            CREATE INDEX gizmo_hub_browse ON gizmo_hub (published,updated);
            CREATE INDEX gizmo_hub_owner ON gizmo_hub (owner_id,updated);
            CREATE INDEX gizmo_hub_author ON gizmo_hub (author,title_key);
            CREATE INDEX gizmo_hub_favorites ON gizmo_hub_like (voter);
            CREATE INDEX gizmo_hub_issue_state ON gizmo_hub_issue (repo,state,author_id);
            CREATE UNIQUE INDEX gizmo_hub_head ON gizmo_hub_version (repo,kind,name) WHERE head=1;
            CREATE INDEX gizmo_hub_page ON gizmo_hub_version (repo,revision DESC,kind,name) WHERE head=1;
            CREATE INDEX gizmo_hub_content_refs ON gizmo_hub_version (content_id);
            """);
        migrationBuilder.Sql(Sqlite ? """
            CREATE TRIGGER gizmo_hub_cleanup AFTER DELETE ON gizmo_hub_version
            BEGIN
                DELETE FROM gizmo_hub_content WHERE id=OLD.content_id
                    AND NOT EXISTS (SELECT 1 FROM gizmo_hub_version WHERE content_id=OLD.content_id);
            END;
            """ : """
            CREATE FUNCTION gizmo_hub_cleanup_content() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                DELETE FROM gizmo_hub_content WHERE id=OLD.content_id
                    AND NOT EXISTS (SELECT 1 FROM gizmo_hub_version WHERE content_id=OLD.content_id);
                RETURN OLD;
            END;
            $$;
            CREATE TRIGGER gizmo_hub_cleanup AFTER DELETE ON gizmo_hub_version
                FOR EACH ROW EXECUTE FUNCTION gizmo_hub_cleanup_content();
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        throw new System.NotSupportedException("Restoring the old GizmoHUB quotas could discard player data.");
    }
}
