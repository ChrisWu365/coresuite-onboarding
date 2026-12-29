using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <summary>
    /// The files of a deleted company still to be removed (Slice 60), a tenant table with row-level security, and the function that
    /// deletes the HR rows of one company that is due. It asks <c>identity</c> only whether it is due (resolved when it is called).
    /// </summary>
    public partial class Slice60TenantDeletion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "deleted_files",
                schema: "hr",
                columns: table => new
                {
                    storage_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    tenant_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_deleted_files", x => new { x.tenant_id, x.storage_key });
                });

            migrationBuilder.Sql("""
                ALTER TABLE hr.deleted_files ENABLE ROW LEVEL SECURITY;
                CREATE POLICY tenant_isolation ON hr.deleted_files FOR ALL TO PUBLIC
                    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), ''))
                    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), ''));
                """);

            migrationBuilder.Sql("""
                CREATE FUNCTION hr.delete_due_tenant(p_tenant_id text)
                RETURNS TABLE (table_name text, row_count bigint)
                LANGUAGE plpgsql
                SECURITY DEFINER
                SET search_path = pg_catalog, pg_temp
                AS $$
                DECLARE
                    target text;
                BEGIN
                    IF identity.tenant_deletion_due(p_tenant_id) IS NOT TRUE THEN
                        RAISE EXCEPTION 'The company is not due for deletion.';
                    END IF;

                    -- The owner of the tables is not held back by row-level security: every statement names the tenant.
                    INSERT INTO hr.deleted_files (tenant_id, storage_key)
                    SELECT d.tenant_id, d.storage_key FROM hr.documents d WHERE d.tenant_id = p_tenant_id
                    ON CONFLICT DO NOTHING;

                    -- The references that form circles.
                    UPDATE hr.candidates SET converted_employee_id = NULL, contract_template_version_id = NULL WHERE tenant_id = p_tenant_id;
                    UPDATE hr.employees SET previous_employee_id = NULL WHERE tenant_id = p_tenant_id;

                    -- In an order the RESTRICT keys allow: what points at a row goes before it.
                    FOREACH target IN ARRAY ARRAY[
                        'email_outbox',
                        'hs_links',
                        'sensitive_views',
                        'employee_sites',
                        'hs_acknowledgements',
                        'candidate_hs_versions',
                        'hs_inductions',
                        'contract_signatures',
                        'contracts',
                        'hs_document_versions',
                        'hs_documents',
                        'contract_template_versions',
                        'contract_templates',
                        'documents',
                        'employees',
                        'candidates',
                        'sites',
                        'data_exports',
                        'email_templates',
                        'audit_logs']
                    LOOP
                        EXECUTE format('DELETE FROM hr.%I WHERE tenant_id = $1', target) USING p_tenant_id;
                        GET DIAGNOSTICS row_count = ROW_COUNT;
                        table_name := 'hr.' || target;
                        RETURN NEXT;
                    END LOOP;
                END
                $$;

                REVOKE ALL ON FUNCTION hr.delete_due_tenant(text) FROM PUBLIC;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION hr.delete_due_tenant(text);");
            migrationBuilder.DropTable(
                name: "deleted_files",
                schema: "hr");
        }
    }
}
