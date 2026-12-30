using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Identity.Migrations
{
    /// <inheritdoc />
    public partial class Slice55SiteLimit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid[]>(
                name: "site_ids",
                schema: "identity",
                table: "tenant_members",
                type: "uuid[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<bool>(
                name: "site_limited",
                schema: "identity",
                table: "tenant_members",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid[]>(
                name: "site_ids",
                schema: "identity",
                table: "tenant_invitations",
                type: "uuid[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<bool>(
                name: "site_limited",
                schema: "identity",
                table: "tenant_invitations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddCheckConstraint(
                name: "ck_tenant_members_site_limit",
                schema: "identity",
                table: "tenant_members",
                sql: "site_limited OR cardinality(site_ids) = 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tenant_invitations_site_limit",
                schema: "identity",
                table: "tenant_invitations",
                sql: "site_limited OR cardinality(site_ids) = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Dropping the columns would open everything to a limited member (AC-55.8).
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM identity.tenant_members WHERE site_limited)
                        OR EXISTS (SELECT 1 FROM identity.tenant_invitations WHERE site_limited AND status = 'Pending') THEN
                        RAISE EXCEPTION 'Rolling back is refused: a member or an open invitation is limited to sites. Remove every limit first.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "ck_tenant_members_site_limit",
                schema: "identity",
                table: "tenant_members");

            migrationBuilder.DropCheckConstraint(
                name: "ck_tenant_invitations_site_limit",
                schema: "identity",
                table: "tenant_invitations");

            migrationBuilder.DropColumn(
                name: "site_ids",
                schema: "identity",
                table: "tenant_members");

            migrationBuilder.DropColumn(
                name: "site_limited",
                schema: "identity",
                table: "tenant_members");

            migrationBuilder.DropColumn(
                name: "site_ids",
                schema: "identity",
                table: "tenant_invitations");

            migrationBuilder.DropColumn(
                name: "site_limited",
                schema: "identity",
                table: "tenant_invitations");
        }
    }
}
