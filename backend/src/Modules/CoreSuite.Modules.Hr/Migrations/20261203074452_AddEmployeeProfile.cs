using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <inheritdoc />
    public partial class AddEmployeeProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "address",
                schema: "hr",
                table: "employees",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "date_of_birth",
                schema: "hr",
                table: "employees",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "emergency_contact_name",
                schema: "hr",
                table: "employees",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "emergency_contact_phone",
                schema: "hr",
                table: "employees",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "emergency_contact_relationship",
                schema: "hr",
                table: "employees",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "phone",
                schema: "hr",
                table: "employees",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "start_date",
                schema: "hr",
                table: "employees",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "address",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "date_of_birth",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "emergency_contact_name",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "emergency_contact_phone",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "emergency_contact_relationship",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "phone",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "start_date",
                schema: "hr",
                table: "employees");
        }
    }
}
