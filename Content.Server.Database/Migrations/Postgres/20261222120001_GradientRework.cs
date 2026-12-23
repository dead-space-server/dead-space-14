// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Content.Server.Database.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class GradientRework : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "body_gradient_enabled",
                table: "profile",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "body_gradient_color",
                table: "profile",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "body_gradient_style",
                table: "profile",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<float>(
                name: "body_gradient_density",
                table: "profile",
                type: "real",
                nullable: false,
                defaultValue: 0.5f);

            migrationBuilder.AddColumn<float>(
                name: "body_gradient_transition",
                table: "profile",
                type: "real",
                nullable: false,
                defaultValue: 0.5f);

            migrationBuilder.AddColumn<bool>(
                name: "facial_hair_gradient_enabled",
                table: "profile",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "facial_hair_gradient_color",
                table: "profile",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "facial_hair_gradient_style",
                table: "profile",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<float>(
                name: "facial_hair_gradient_density",
                table: "profile",
                type: "real",
                nullable: false,
                defaultValue: 0.5f);

            migrationBuilder.AddColumn<float>(
                name: "facial_hair_gradient_transition",
                table: "profile",
                type: "real",
                nullable: false,
                defaultValue: 0.5f);

            migrationBuilder.AddColumn<int>(
                name: "hair_gradient_style",
                table: "profile",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<float>(
                name: "hair_gradient_density",
                table: "profile",
                type: "real",
                nullable: false,
                defaultValue: 0.5f);

            migrationBuilder.AddColumn<float>(
                name: "hair_gradient_transition",
                table: "profile",
                type: "real",
                nullable: false,
                defaultValue: 0.5f);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "hair_gradient_transition",
                table: "profile");

            migrationBuilder.DropColumn(
                name: "hair_gradient_density",
                table: "profile");

            migrationBuilder.DropColumn(
                name: "hair_gradient_style",
                table: "profile");

            migrationBuilder.DropColumn(
                name: "facial_hair_gradient_transition",
                table: "profile");

            migrationBuilder.DropColumn(
                name: "facial_hair_gradient_density",
                table: "profile");

            migrationBuilder.DropColumn(
                name: "facial_hair_gradient_style",
                table: "profile");

            migrationBuilder.DropColumn(
                name: "facial_hair_gradient_color",
                table: "profile");

            migrationBuilder.DropColumn(
                name: "facial_hair_gradient_enabled",
                table: "profile");

            migrationBuilder.DropColumn(
                name: "body_gradient_transition",
                table: "profile");

            migrationBuilder.DropColumn(
                name: "body_gradient_density",
                table: "profile");

            migrationBuilder.DropColumn(
                name: "body_gradient_style",
                table: "profile");

            migrationBuilder.DropColumn(
                name: "body_gradient_color",
                table: "profile");

            migrationBuilder.DropColumn(
                name: "body_gradient_enabled",
                table: "profile");
        }
    }
}
