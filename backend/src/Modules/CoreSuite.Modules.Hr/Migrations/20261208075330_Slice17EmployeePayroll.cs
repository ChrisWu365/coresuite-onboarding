using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <inheritdoc />
    public partial class Slice17EmployeePayroll : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "bank_account",
                schema: "hr",
                table: "employees",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ird_number",
                schema: "hr",
                table: "employees",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "kiwisaver_rate",
                schema: "hr",
                table: "employees",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "kiwisaver_status",
                schema: "hr",
                table: "employees",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "tax_code",
                schema: "hr",
                table: "employees",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "visa_expiry_date",
                schema: "hr",
                table: "employees",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "work_rights_status",
                schema: "hr",
                table: "employees",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "bank_account",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "ird_number",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "kiwisaver_rate",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "kiwisaver_status",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "tax_code",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "visa_expiry_date",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "work_rights_status",
                schema: "hr",
                table: "employees");
        }
    }
}
