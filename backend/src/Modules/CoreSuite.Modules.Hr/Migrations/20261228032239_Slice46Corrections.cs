using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <summary>
    /// Slice 46: the candidate status <c>Rejected</c> becomes <c>Closed</c> (history rows keep the old name), and employees remember the
    /// status their offboarding started from, taken for the open ones from the history (<c>Active</c> without a row). Run by the table
    /// owner, which row-level security does not apply to, so every tenant's rows are reached.
    /// </summary>
    public partial class Slice46Corrections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "status_before_offboarding",
                schema: "hr",
                table: "employees",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.Sql("UPDATE hr.candidates SET status = 'Closed' WHERE status = 'Rejected';");

            migrationBuilder.Sql(
                """
                UPDATE hr.employees AS employee SET status_before_offboarding = coalesce(
                    (SELECT log.from_status FROM hr.audit_logs AS log
                     WHERE log.tenant_id = employee.tenant_id AND log.entity_type = 'Employee' AND log.entity_id = employee.id
                         AND log.action = 'OffboardingStarted'
                     ORDER BY log.occurred_at DESC, log.id DESC
                     LIMIT 1),
                    'Active')
                WHERE employee.lifecycle_status = 'OffboardingInProgress';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE hr.candidates SET status = 'Rejected' WHERE status = 'Closed';");

            migrationBuilder.DropColumn(
                name: "status_before_offboarding",
                schema: "hr",
                table: "employees");
        }
    }
}
