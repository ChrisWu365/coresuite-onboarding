using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <summary>
    /// The site limit in the database (Slice 55): a restrictive policy <c>site_limit</c>, beside <c>tenant_isolation</c>, on every
    /// tenant table of <c>hr</c>. A limited connection writes only <c>hs_acknowledgements</c>, <c>hs_links</c>,
    /// <c>email_outbox</c> and <c>audit_logs</c>, the latter two without reading others' rows. A connection
    /// with <c>app.site_access</c> = <c>all</c> sees everything of its tenant; one with <c>app.site_ids</c> sees the people at those
    /// sites; one with neither sees no person and no site. No column or row changes.
    /// </summary>
    public partial class Slice55SiteLimit : Migration
    {
        // A missing setting reads as NULL, so the condition is not true: closed, without an error.
        private const string All = "(SELECT current_setting('app.site_access', true)) = 'all'";

        // The cast makes ANY compare with the array's elements; without it PostgreSQL reads a subquery that returns arrays.
        private const string Ids = "(SELECT NULLIF(current_setting('app.site_ids', true), '')::uuid[])::uuid[]";

        // Per table what is read and what is written. Current and planned assignments at the member's sites, by the New Zealand day.
        private const string Assignment =
            $"{All} OR (site_id = ANY({Ids}) AND is_active AND (end_date IS NULL OR end_date >= (now() AT TIME ZONE 'Pacific/Auckland')::date))";

        // The subquery is itself limited by the policy of employee_sites; the one on employees by that of employees.
        private const string Employee = $"{All} OR id IN (SELECT employee_id FROM hr.employee_sites)";
        private const string OfEmployee = $"{All} OR employee_id IN (SELECT id FROM hr.employees)";

        // Files of H&S documents only (type 5) that belong to nobody.
        private const string CompanyFile = $"{All} OR (document_type_id = 5 AND employee_id IS NULL AND candidate_id IS NULL)";

        // A limited member reads no history, but what they do to their own people is still written.
        private const string HistoryWrite = $"{All} OR (entity_type = 'Employee' AND entity_id IN (SELECT id FROM hr.employees))";

        // Read by a limited connection but never written by it: WITH CHECK refuses the write (SELECT ... FOR SHARE checks only
        // USING, so the locks still work), and a second policy refuses DELETE, which checks only USING.
        private static readonly (string Table, string Using)[] ReadOnly =
        [
            ("sites", $"{All} OR id = ANY({Ids})"),
            ("employee_sites", Assignment),
            ("employees", Employee),
            ("documents", CompanyFile),
            // About the company, so everything of them is read.
            ("hs_documents", "true"),
            ("hs_document_versions", "true"),
        ];

        private static readonly (string Table, string Using, string Check)[] Policies =
        [
            .. ReadOnly.Select(policy => (policy.Table, policy.Using, All)),
            ("hs_acknowledgements", OfEmployee, OfEmployee),
            ("hs_links", OfEmployee, OfEmployee),
            ("email_outbox", OfEmployee, OfEmployee),
            ("audit_logs", All, HistoryWrite),
            ("candidate_hs_versions", All, All),
            ("candidates", All, All),
            ("contract_signatures", All, All),
            ("contract_template_versions", All, All),
            ("contract_templates", All, All),
            ("contracts", All, All),
            ("data_exports", All, All),
            ("deleted_files", All, All),
            ("email_templates", All, All),
            ("hs_inductions", All, All),
            ("sensitive_views", All, All),
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var (table, read, write) in Policies)
            {
                migrationBuilder.Sql($"CREATE POLICY site_limit ON hr.{table} AS RESTRICTIVE FOR ALL TO PUBLIC USING ({read}) WITH CHECK ({write});");
            }

            foreach (var (table, _) in ReadOnly)
            {
                migrationBuilder.Sql($"CREATE POLICY site_limit_delete ON hr.{table} AS RESTRICTIVE FOR DELETE TO PUBLIC USING ({All});");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Without the policies a limited member would see everybody (AC-55.8). Skipped when the columns are gone already.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM information_schema.columns
                               WHERE table_schema = 'identity' AND table_name = 'tenant_members' AND column_name = 'site_limited') THEN
                        IF EXISTS (SELECT 1 FROM identity.tenant_members WHERE site_limited)
                            OR EXISTS (SELECT 1 FROM identity.tenant_invitations WHERE site_limited AND status = 'Pending') THEN
                            RAISE EXCEPTION 'Rolling back is refused: a member or an open invitation is limited to sites. Remove every limit first.';
                        END IF;
                    END IF;
                END $$;
                """);

            foreach (var (table, _) in ReadOnly)
            {
                migrationBuilder.Sql($"DROP POLICY site_limit_delete ON hr.{table};");
            }

            foreach (var (table, _, _) in Policies)
            {
                migrationBuilder.Sql($"DROP POLICY site_limit ON hr.{table};");
            }
        }
    }
}
