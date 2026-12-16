using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Identity.Migrations
{
    /// <inheritdoc />
    public partial class AddTenants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tenants",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenants", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "tenant_members",
                schema: "identity",
                columns: table => new
                {
                    tenant_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_members", x => new { x.tenant_id, x.user_id });
                    table.ForeignKey(
                        name: "FK_tenant_members_AspNetUsers_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_tenant_members_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_tenant_members_user_id",
                schema: "identity",
                table: "tenant_members",
                column: "user_id");

            // The existing business becomes the first tenant, and every administrator a member of it. This runs
            // once; later starts never give a membership back (IdentitySeeder). The values are literals on purpose:
            // an applied migration must not change when a constant is renamed (a test pins them to the constants).
            migrationBuilder.Sql(
                """
                INSERT INTO identity.tenants (id, name, created_at, updated_at)
                VALUES ('0197f3a0-0000-7000-8000-000000000001', 'A Company', now(), now());
                """);
            migrationBuilder.Sql(
                """
                INSERT INTO identity.tenant_members (tenant_id, user_id, created_at)
                SELECT '0197f3a0-0000-7000-8000-000000000001', user_role."UserId", now()
                FROM identity."AspNetUserRoles" user_role
                JOIN identity."AspNetRoles" identity_role ON identity_role."Id" = user_role."RoleId"
                WHERE identity_role."Name" = 'Admin';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tenant_members",
                schema: "identity");

            migrationBuilder.DropTable(
                name: "tenants",
                schema: "identity");
        }
    }
}
