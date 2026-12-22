using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Identity.Migrations
{
    /// <inheritdoc />
    public partial class Slice42PlatformInvitations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "by_platform",
                schema: "identity",
                table: "tenant_invitations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // The platform wrote one history row per invitation it made, with the invitation as its subject: those are the platform's.
            migrationBuilder.Sql(
                """
                UPDATE identity.tenant_invitations SET by_platform = true
                WHERE id IN (SELECT subject_id FROM identity.audit_logs
                             WHERE action IN ('TenantOwnerInvited', 'TenantOwnerReplacementInvited') AND subject_id IS NOT NULL);
                """);

            migrationBuilder.CreateIndex(
                name: "ux_tenant_invitations_platform",
                schema: "identity",
                table: "tenant_invitations",
                column: "tenant_id",
                unique: true,
                filter: "status = 'Pending' AND by_platform");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_tenant_invitations_platform",
                schema: "identity",
                table: "tenant_invitations");

            migrationBuilder.DropColumn(
                name: "by_platform",
                schema: "identity",
                table: "tenant_invitations");
        }
    }
}
