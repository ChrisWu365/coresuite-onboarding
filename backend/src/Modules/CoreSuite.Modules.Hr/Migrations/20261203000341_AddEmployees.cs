using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <inheritdoc />
    public partial class AddEmployees : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "employees",
                schema: "hr",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    candidate_id = table.Column<Guid>(type: "uuid", nullable: false),
                    full_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    position_title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    lifecycle_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    email = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_employees", x => x.id);
                    table.ForeignKey(
                        name: "FK_employees_candidates_candidate_id",
                        column: x => x.candidate_id,
                        principalSchema: "hr",
                        principalTable: "candidates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_documents_employee_id",
                schema: "hr",
                table: "documents",
                column: "employee_id");

            migrationBuilder.CreateIndex(
                name: "ux_candidates_converted_employee_id",
                schema: "hr",
                table: "candidates",
                column: "converted_employee_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_employees_candidate_id",
                schema: "hr",
                table: "employees",
                column: "candidate_id",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_candidates_employees_converted_employee_id",
                schema: "hr",
                table: "candidates",
                column: "converted_employee_id",
                principalSchema: "hr",
                principalTable: "employees",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_documents_employees_employee_id",
                schema: "hr",
                table: "documents",
                column: "employee_id",
                principalSchema: "hr",
                principalTable: "employees",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_candidates_employees_converted_employee_id",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropForeignKey(
                name: "FK_documents_employees_employee_id",
                schema: "hr",
                table: "documents");

            migrationBuilder.DropTable(
                name: "employees",
                schema: "hr");

            migrationBuilder.DropIndex(
                name: "IX_documents_employee_id",
                schema: "hr",
                table: "documents");

            migrationBuilder.DropIndex(
                name: "ux_candidates_converted_employee_id",
                schema: "hr",
                table: "candidates");
        }
    }
}
