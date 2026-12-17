using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <summary>
    /// Row-level security on the tenant tables (Slice 30): the database itself shows a connection only the rows of the tenant named in
    /// <c>app.tenant_id</c>, and none when there is no tenant. No column or row changes. The policy is <c>TO PUBLIC</c>, so a dump of the
    /// tables does not depend on a role. The owner of the tables is not subject to it (it runs the migrations and the start-up seeding).
    /// </summary>
    public partial class Slice30RowLevelSecurity : Migration
    {
        // The 18 tables of the hr schema that belong to a tenant (every table except the shared document_types).
        private static readonly string[] TenantTables =
        [
            "audit_logs", "candidate_hs_versions", "candidates", "contract_signatures", "contract_template_versions", "contract_templates",
            "contracts", "documents", "email_outbox", "email_templates", "employee_sites", "employees", "hs_acknowledgements",
            "hs_document_versions", "hs_documents", "hs_inductions", "hs_links", "sites",
        ];

        // An empty value (a connection with no tenant, or the placeholder of an unknown portal link) matches no row: NULL is never equal.
        private const string Condition = "tenant_id = NULLIF(current_setting('app.tenant_id', true), '')";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var table in TenantTables)
            {
                migrationBuilder.Sql($"ALTER TABLE hr.{table} ENABLE ROW LEVEL SECURITY;");
                migrationBuilder.Sql($"CREATE POLICY tenant_isolation ON hr.{table} FOR ALL TO PUBLIC USING ({Condition}) WITH CHECK ({Condition});");
            }

            // The one read across tenants: which tenant owns a portal link. SECURITY DEFINER runs as the owner of the tables, so it sees
            // every row; it returns the tenant id and nothing else, takes the token's hash (never the token), fixes its search path so
            // no object of another schema can stand in for a table, and only the application role may call it.
            migrationBuilder.Sql("""
                CREATE FUNCTION hr.tenant_of_portal_link(p_token_hash character)
                RETURNS text
                LANGUAGE sql
                STABLE
                SECURITY DEFINER
                SET search_path = pg_catalog, pg_temp
                AS $$
                    SELECT coalesce(
                        (SELECT c.tenant_id FROM hr.candidates c WHERE c.token_hash = p_token_hash LIMIT 1),
                        (SELECT l.tenant_id FROM hr.hs_links l WHERE l.token_hash = p_token_hash LIMIT 1))
                $$;
                """);
            migrationBuilder.Sql("REVOKE ALL ON FUNCTION hr.tenant_of_portal_link(character) FROM PUBLIC;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION hr.tenant_of_portal_link(character);");
            foreach (var table in TenantTables)
            {
                migrationBuilder.Sql($"DROP POLICY tenant_isolation ON hr.{table};");
                migrationBuilder.Sql($"ALTER TABLE hr.{table} DISABLE ROW LEVEL SECURITY;");
            }
        }
    }
}
