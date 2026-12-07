using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <inheritdoc />
    public partial class AddNzOnboardingDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "bank_account",
                schema: "hr",
                table: "candidates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "health_declarations",
                schema: "hr",
                table: "candidates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ird_number",
                schema: "hr",
                table: "candidates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "kiwisaver_rate",
                schema: "hr",
                table: "candidates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "kiwisaver_status",
                schema: "hr",
                table: "candidates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legal_first_name",
                schema: "hr",
                table: "candidates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legal_last_name",
                schema: "hr",
                table: "candidates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legal_middle_name",
                schema: "hr",
                table: "candidates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "pay_rate",
                schema: "hr",
                table: "candidates",
                type: "numeric(8,2)",
                precision: 8,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "tax_code",
                schema: "hr",
                table: "candidates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "visa_expiry_date",
                schema: "hr",
                table: "candidates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "work_rights_status",
                schema: "hr",
                table: "candidates",
                type: "text",
                nullable: true);

            migrationBuilder.InsertData(
                schema: "hr",
                table: "document_types",
                columns: new[] { "id", "code", "name" },
                values: new object[] { (short)8, "RightToWork", "Right to work" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "hr",
                table: "document_types",
                keyColumn: "id",
                keyValue: (short)8);

            migrationBuilder.DropColumn(
                name: "bank_account",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "health_declarations",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "ird_number",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "kiwisaver_rate",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "kiwisaver_status",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "legal_first_name",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "legal_last_name",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "legal_middle_name",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "pay_rate",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "tax_code",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "visa_expiry_date",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "work_rights_status",
                schema: "hr",
                table: "candidates");
        }
    }
}
