using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Identity.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Added empty and filled below, so the existing members can be given a role before the column turns required.
            migrationBuilder.AddColumn<Guid>(
                name: "role_id",
                schema: "identity",
                table: "tenant_members",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "tenant_roles",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    system_key = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_roles", x => x.id);
                    table.UniqueConstraint("ak_tenant_roles_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "FK_tenant_roles_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "identity",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_tenant_members_tenant_id_role_id",
                schema: "identity",
                table: "tenant_members",
                columns: new[] { "tenant_id", "role_id" });

            migrationBuilder.CreateIndex(
                name: "ux_tenant_roles_tenant_id_name",
                schema: "identity",
                table: "tenant_roles",
                columns: new[] { "tenant_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_tenant_roles_tenant_id_system_key",
                schema: "identity",
                table: "tenant_roles",
                columns: new[] { "tenant_id", "system_key" },
                unique: true);

            // Every existing tenant gets the three system roles (the names are literals on purpose: an applied migration must not
            // change when a constant is renamed, as in AddTenants), and every existing member becomes Owner, so nobody loses
            // the access they had (AC-31.1).
            migrationBuilder.Sql(
                """
                INSERT INTO identity.tenant_roles (id, tenant_id, name, system_key)
                SELECT gen_random_uuid(), tenant.id, role.name, role.name
                FROM identity.tenants tenant
                CROSS JOIN (VALUES ('Owner'), ('Admin'), ('Member')) AS role (name);
                """);
            migrationBuilder.Sql(
                """
                UPDATE identity.tenant_members member
                SET role_id = role.id
                FROM identity.tenant_roles role
                WHERE role.tenant_id = member.tenant_id AND role.system_key = 'Owner';
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "role_id",
                schema: "identity",
                table: "tenant_members",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_tenant_members_tenant_roles_tenant_id_role_id",
                schema: "identity",
                table: "tenant_members",
                columns: new[] { "tenant_id", "role_id" },
                principalSchema: "identity",
                principalTable: "tenant_roles",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_tenant_members_tenant_roles_tenant_id_role_id",
                schema: "identity",
                table: "tenant_members");

            migrationBuilder.DropTable(
                name: "tenant_roles",
                schema: "identity");

            migrationBuilder.DropIndex(
                name: "ix_tenant_members_tenant_id_role_id",
                schema: "identity",
                table: "tenant_members");

            migrationBuilder.DropColumn(
                name: "role_id",
                schema: "identity",
                table: "tenant_members");
        }
    }
}
