using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <summary>
    /// The log of who viewed sensitive details (Slice 41): a new tenant table with row-level security. Nothing existing changes.
    /// </summary>
    public partial class Slice41SensitiveViews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "sensitive_views",
                schema: "hr",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    viewer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    viewer_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    candidate_id = table.Column<Guid>(type: "uuid", nullable: true),
                    employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                    personal = table.Column<bool>(type: "boolean", nullable: false),
                    health = table.Column<bool>(type: "boolean", nullable: false),
                    pay = table.Column<bool>(type: "boolean", nullable: false),
                    item = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    purpose = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    viewed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sensitive_views", x => x.id);
                    table.CheckConstraint("ck_sensitive_views_one_group", "personal OR health OR pay");
                    table.CheckConstraint("ck_sensitive_views_one_subject", "(employee_id IS NULL) <> (candidate_id IS NULL)");
                    table.ForeignKey(
                        name: "FK_sensitive_views_candidates_tenant_id_candidate_id",
                        columns: x => new { x.tenant_id, x.candidate_id },
                        principalSchema: "hr",
                        principalTable: "candidates",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_sensitive_views_employees_tenant_id_employee_id",
                        columns: x => new { x.tenant_id, x.employee_id },
                        principalSchema: "hr",
                        principalTable: "employees",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_sensitive_views_candidate",
                schema: "hr",
                table: "sensitive_views",
                columns: new[] { "tenant_id", "candidate_id", "viewed_at", "id" },
                descending: new[] { false, false, true, true },
                filter: "candidate_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_sensitive_views_employee",
                schema: "hr",
                table: "sensitive_views",
                columns: new[] { "tenant_id", "employee_id", "viewed_at", "id" },
                descending: new[] { false, false, true, true },
                filter: "employee_id IS NOT NULL");

            // Row-level security like every tenant table (Slice 30): a connection sees only the rows of the tenant named in
            // app.tenant_id, none without one. The write rights of the application role are narrowed at every start (DatabaseRoleSetup).
            migrationBuilder.Sql("ALTER TABLE hr.sensitive_views ENABLE ROW LEVEL SECURITY;");
            migrationBuilder.Sql(
                "CREATE POLICY tenant_isolation ON hr.sensitive_views FOR ALL TO PUBLIC "
                + "USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')) "
                + "WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), ''));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The policy goes with the table.
            migrationBuilder.DropTable(
                name: "sensitive_views",
                schema: "hr");
        }
    }
}
