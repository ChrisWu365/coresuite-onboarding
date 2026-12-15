using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <inheritdoc />
    public partial class Slice27AssignmentDates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_employee_sites_active_matches_end",
                schema: "hr",
                table: "employee_sites");

            migrationBuilder.AddCheckConstraint(
                name: "ck_employee_sites_active_matches_end",
                schema: "hr",
                table: "employee_sites",
                sql: "is_active OR end_date IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_employee_sites_active_matches_end",
                schema: "hr",
                table: "employee_sites");

            migrationBuilder.AddCheckConstraint(
                name: "ck_employee_sites_active_matches_end",
                schema: "hr",
                table: "employee_sites",
                sql: "is_active = (end_date IS NULL)");
        }
    }
}
