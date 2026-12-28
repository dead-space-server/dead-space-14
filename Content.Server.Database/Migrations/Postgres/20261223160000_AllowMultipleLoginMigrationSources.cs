// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using Content.Server.Database;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Content.Server.Database.Migrations.Postgres
{
    [DbContext(typeof(PostgresServerDbContext))]
    [Migration("20261223160000_AllowMultipleLoginMigrationSources")]
    public partial class AllowMultipleLoginMigrationSources : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_user_id_login_migrations_new_user_id",
                table: "user_id_login_migrations");

            migrationBuilder.CreateIndex(
                name: "IX_user_id_login_migrations_new_user_id",
                table: "user_id_login_migrations",
                column: "new_user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_user_id_login_migrations_new_user_id",
                table: "user_id_login_migrations");

            migrationBuilder.CreateIndex(
                name: "IX_user_id_login_migrations_new_user_id",
                table: "user_id_login_migrations",
                column: "new_user_id",
                unique: true);
        }
    }
}
