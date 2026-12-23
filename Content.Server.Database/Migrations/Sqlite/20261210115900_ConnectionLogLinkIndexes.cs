// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Content.Server.Database.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class ConnectionLogLinkIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Raw SQL on purpose: the model is unchanged, these only speed up looking up linked accounts.
            migrationBuilder.Sql("CREATE INDEX IF NOT EXISTS \"IX_connection_log_address_time\" ON connection_log (address, time);");
            migrationBuilder.Sql("CREATE INDEX IF NOT EXISTS \"IX_connection_log_hwid_type_hwid_time\" ON connection_log (hwid_type, hwid, time);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_connection_log_address_time\";");
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_connection_log_hwid_type_hwid_time\";");
        }
    }
}
