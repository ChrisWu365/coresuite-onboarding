using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <summary>
    /// The record of data exports (Slice 51): a new tenant table with row-level security. Nothing existing changes.
    /// </summary>
    public partial class Slice51DataExports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "data_exports",
                schema: "hr",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    file_count = table.Column<int>(type: "integer", nullable: true),
                    missing_file_count = table.Column<int>(type: "integer", nullable: true),
                    size_bytes = table.Column<long>(type: "bigint", nullable: true),
                    tenant_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_data_exports", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_data_exports_requested_at",
                schema: "hr",
                table: "data_exports",
                columns: new[] { "tenant_id", "requested_at", "id" },
                descending: new[] { false, true, true });

            // Row-level security like every tenant table (Slice 30). The application role's right to delete is taken away at every
            // start (DatabaseRoleSetup).
            migrationBuilder.Sql("ALTER TABLE hr.data_exports ENABLE ROW LEVEL SECURITY;");
            migrationBuilder.Sql(
                "CREATE POLICY tenant_isolation ON hr.data_exports FOR ALL TO PUBLIC "
                + "USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')) "
                + "WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), ''));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The policy goes with the table.
            migrationBuilder.DropTable(
                name: "data_exports",
                schema: "hr");
        }
    }
}
