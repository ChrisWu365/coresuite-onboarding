using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <inheritdoc />
    public partial class Slice26Rehire : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_employees_email_fingerprint",
                schema: "hr",
                table: "employees");

            migrationBuilder.AddColumn<Guid>(
                name: "previous_employee_id",
                schema: "hr",
                table: "employees",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_employees_email_fingerprint_inactive",
                schema: "hr",
                table: "employees",
                column: "email_fingerprint",
                filter: "lifecycle_status = 'Inactive'");

            migrationBuilder.CreateIndex(
                name: "ux_employees_email_fingerprint",
                schema: "hr",
                table: "employees",
                column: "email_fingerprint",
                unique: true,
                filter: "email_fingerprint IS NOT NULL AND lifecycle_status <> 'Inactive'");

            migrationBuilder.CreateIndex(
                name: "ux_employees_previous_employee_id",
                schema: "hr",
                table: "employees",
                column: "previous_employee_id",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_employees_employees_previous_employee_id",
                schema: "hr",
                table: "employees",
                column: "previous_employee_id",
                principalSchema: "hr",
                principalTable: "employees",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_employees_employees_previous_employee_id",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropIndex(
                name: "ix_employees_email_fingerprint_inactive",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropIndex(
                name: "ux_employees_email_fingerprint",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropIndex(
                name: "ux_employees_previous_employee_id",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "previous_employee_id",
                schema: "hr",
                table: "employees");

            migrationBuilder.CreateIndex(
                name: "ux_employees_email_fingerprint",
                schema: "hr",
                table: "employees",
                column: "email_fingerprint",
                unique: true,
                filter: "email_fingerprint IS NOT NULL");
        }
    }
}
