using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <inheritdoc />
    public partial class AddEmailFingerprint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Nullable: existing rows are filled by the startup backfill, which needs the data encryption key.
            migrationBuilder.AddColumn<string>(
                name: "email_fingerprint",
                schema: "hr",
                table: "employees",
                type: "character varying(44)",
                maxLength: 44,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "email_fingerprint",
                schema: "hr",
                table: "candidates",
                type: "character varying(44)",
                maxLength: 44,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_employees_email_fingerprint",
                schema: "hr",
                table: "employees",
                column: "email_fingerprint",
                unique: true,
                filter: "email_fingerprint IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_candidates_email_fingerprint",
                schema: "hr",
                table: "candidates",
                column: "email_fingerprint");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_employees_email_fingerprint",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropIndex(
                name: "ix_candidates_email_fingerprint",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "email_fingerprint",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "email_fingerprint",
                schema: "hr",
                table: "candidates");
        }
    }
}
