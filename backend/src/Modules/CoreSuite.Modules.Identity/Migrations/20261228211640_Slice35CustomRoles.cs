using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Identity.Migrations
{
    /// <inheritdoc />
    public partial class Slice35CustomRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_tenant_roles_tenant_id_name",
                schema: "identity",
                table: "tenant_roles");

            migrationBuilder.AlterColumn<string>(
                name: "system_key",
                schema: "identity",
                table: "tenant_roles",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20);

            migrationBuilder.AddColumn<List<string>>(
                name: "permissions",
                schema: "identity",
                table: "tenant_roles",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'::text[]");

            migrationBuilder.AlterColumn<Guid>(
                name: "role_id",
                schema: "identity",
                table: "tenant_invitations",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tenant_roles_system_permissions",
                schema: "identity",
                table: "tenant_roles",
                sql: "system_key IS NULL OR cardinality(permissions) = 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tenant_invitations_pending_role",
                schema: "identity",
                table: "tenant_invitations",
                sql: "status <> 'Pending' OR role_id IS NOT NULL");

            // A role name is unique in its tenant ignoring case (AC-35.3); EF cannot model an index on an expression.
            migrationBuilder.Sql("CREATE UNIQUE INDEX ux_tenant_roles_tenant_id_name ON identity.tenant_roles (tenant_id, lower(name));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The older schema cannot hold a custom role or an invitation without a role. Converting them would change who may do
            // what, so the rollback stops here, before anything changes.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM identity.tenant_roles WHERE system_key IS NULL)
                        OR EXISTS (SELECT 1 FROM identity.tenant_invitations WHERE role_id IS NULL) THEN
                        RAISE EXCEPTION 'Cannot roll back Slice35CustomRoles: custom roles or invitations without a role exist. Nothing was changed.';
                    END IF;
                END $$;
                """);

            migrationBuilder.Sql("DROP INDEX identity.ux_tenant_roles_tenant_id_name;");

            migrationBuilder.DropCheckConstraint(
                name: "ck_tenant_roles_system_permissions",
                schema: "identity",
                table: "tenant_roles");

            migrationBuilder.DropCheckConstraint(
                name: "ck_tenant_invitations_pending_role",
                schema: "identity",
                table: "tenant_invitations");

            migrationBuilder.DropColumn(
                name: "permissions",
                schema: "identity",
                table: "tenant_roles");

            migrationBuilder.AlterColumn<string>(
                name: "system_key",
                schema: "identity",
                table: "tenant_roles",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "role_id",
                schema: "identity",
                table: "tenant_invitations",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_tenant_roles_tenant_id_name",
                schema: "identity",
                table: "tenant_roles",
                columns: new[] { "tenant_id", "name" },
                unique: true);
        }
    }
}
