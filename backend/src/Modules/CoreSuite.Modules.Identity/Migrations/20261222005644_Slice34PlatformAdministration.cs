using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Identity.Migrations
{
    /// <inheritdoc />
    public partial class Slice34PlatformAdministration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "note",
                schema: "identity",
                table: "audit_logs",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "platform_admins",
                schema: "identity",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    granted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_platform_admins", x => x.user_id);
                    table.ForeignKey(
                        name: "FK_platform_admins_AspNetUsers_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // A company name is unique ignoring case. EF cannot model an expression index, so it is SQL (as ix_sites_name_lower).
            migrationBuilder.Sql("CREATE UNIQUE INDEX ux_tenants_name_lower ON identity.tenants (lower(name));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX identity.ux_tenants_name_lower;");

            migrationBuilder.DropTable(
                name: "platform_admins",
                schema: "identity");

            migrationBuilder.DropColumn(
                name: "note",
                schema: "identity",
                table: "audit_logs");
        }
    }
}
