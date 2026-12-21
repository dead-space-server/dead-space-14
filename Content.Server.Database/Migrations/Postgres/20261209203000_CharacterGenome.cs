// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Microsoft.EntityFrameworkCore.Migrations;

namespace Content.Server.Database.Migrations.Postgres;

public sealed partial class CharacterGenome : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("genome_key", "profile", type: "text", nullable: true);
        migrationBuilder.AddColumn<int>("body_height", "profile", type: "integer", defaultValue: 100);
        migrationBuilder.AddColumn<int>("body_build", "profile", type: "integer", defaultValue: 100);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("genome_key", "profile");
        migrationBuilder.DropColumn("body_height", "profile");
        migrationBuilder.DropColumn("body_build", "profile");
    }
}
