using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <inheritdoc />
    public partial class Slice39TenantData : Migration
    {
        // A literal, like the Identity migration AddTenants: an applied migration must not change when DefaultTenant is renamed.
        private const string DefaultTenantId = "0197f3a0-0000-7000-8000-000000000001";

        // The 18 tables of the hr schema that belong to a tenant (every table except the shared document_types).
        private static readonly string[] TenantTables =
        [
            "audit_logs", "candidate_hs_versions", "candidates", "contract_signatures", "contract_template_versions", "contract_templates",
            "contracts", "documents", "email_outbox", "email_templates", "employee_sites", "employees", "hs_acknowledgements",
            "hs_document_versions", "hs_documents", "hs_inductions", "hs_links", "sites",
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_candidate_hs_versions_candidates_candidate_id",
                schema: "hr",
                table: "candidate_hs_versions");

            migrationBuilder.DropForeignKey(
                name: "FK_candidate_hs_versions_hs_document_versions_hs_document_vers~",
                schema: "hr",
                table: "candidate_hs_versions");

            migrationBuilder.DropForeignKey(
                name: "FK_candidates_contract_template_versions_contract_template_ver~",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropForeignKey(
                name: "FK_candidates_employees_converted_employee_id",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropForeignKey(
                name: "FK_contract_signatures_candidates_candidate_id",
                schema: "hr",
                table: "contract_signatures");

            migrationBuilder.DropForeignKey(
                name: "FK_contract_signatures_contracts_contract_id",
                schema: "hr",
                table: "contract_signatures");

            migrationBuilder.DropForeignKey(
                name: "FK_contract_signatures_documents_signed_document_id",
                schema: "hr",
                table: "contract_signatures");

            migrationBuilder.DropForeignKey(
                name: "FK_contract_template_versions_contract_templates_contract_temp~",
                schema: "hr",
                table: "contract_template_versions");

            migrationBuilder.DropForeignKey(
                name: "FK_contract_template_versions_documents_document_id",
                schema: "hr",
                table: "contract_template_versions");

            migrationBuilder.DropForeignKey(
                name: "FK_contracts_candidates_candidate_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropForeignKey(
                name: "FK_contracts_documents_signed_document_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropForeignKey(
                name: "FK_contracts_documents_unsigned_document_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropForeignKey(
                name: "FK_contracts_employees_employee_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropForeignKey(
                name: "FK_documents_candidates_candidate_id",
                schema: "hr",
                table: "documents");

            migrationBuilder.DropForeignKey(
                name: "FK_documents_employees_employee_id",
                schema: "hr",
                table: "documents");

            migrationBuilder.DropForeignKey(
                name: "FK_email_outbox_candidates_candidate_id",
                schema: "hr",
                table: "email_outbox");

            migrationBuilder.DropForeignKey(
                name: "FK_email_outbox_employees_employee_id",
                schema: "hr",
                table: "email_outbox");

            migrationBuilder.DropForeignKey(
                name: "FK_employee_sites_employees_employee_id",
                schema: "hr",
                table: "employee_sites");

            migrationBuilder.DropForeignKey(
                name: "FK_employee_sites_sites_site_id",
                schema: "hr",
                table: "employee_sites");

            migrationBuilder.DropForeignKey(
                name: "FK_employees_candidates_candidate_id",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropForeignKey(
                name: "FK_employees_employees_previous_employee_id",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropForeignKey(
                name: "FK_hs_acknowledgements_employees_employee_id",
                schema: "hr",
                table: "hs_acknowledgements");

            migrationBuilder.DropForeignKey(
                name: "FK_hs_acknowledgements_hs_documents_hs_document_id",
                schema: "hr",
                table: "hs_acknowledgements");

            migrationBuilder.DropForeignKey(
                name: "FK_hs_document_versions_documents_document_id",
                schema: "hr",
                table: "hs_document_versions");

            migrationBuilder.DropForeignKey(
                name: "FK_hs_document_versions_hs_documents_hs_document_id",
                schema: "hr",
                table: "hs_document_versions");

            migrationBuilder.DropForeignKey(
                name: "FK_hs_documents_documents_current_document_id",
                schema: "hr",
                table: "hs_documents");

            migrationBuilder.DropForeignKey(
                name: "FK_hs_inductions_candidates_candidate_id",
                schema: "hr",
                table: "hs_inductions");

            migrationBuilder.DropForeignKey(
                name: "FK_hs_inductions_documents_document_id",
                schema: "hr",
                table: "hs_inductions");

            migrationBuilder.DropForeignKey(
                name: "FK_hs_links_employees_employee_id",
                schema: "hr",
                table: "hs_links");

            migrationBuilder.DropIndex(
                name: "IX_hs_inductions_document_id",
                schema: "hr",
                table: "hs_inductions");

            migrationBuilder.DropIndex(
                name: "ux_hs_inductions_candidate_id",
                schema: "hr",
                table: "hs_inductions");

            migrationBuilder.DropIndex(
                name: "IX_hs_documents_current_document_id",
                schema: "hr",
                table: "hs_documents");

            migrationBuilder.DropIndex(
                name: "IX_hs_document_versions_document_id",
                schema: "hr",
                table: "hs_document_versions");

            migrationBuilder.DropIndex(
                name: "ux_employees_candidate_id",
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

            migrationBuilder.DropIndex(
                name: "ix_employee_sites_site_id",
                schema: "hr",
                table: "employee_sites");

            migrationBuilder.DropIndex(
                name: "ux_email_templates_key",
                schema: "hr",
                table: "email_templates");

            migrationBuilder.DropIndex(
                name: "IX_email_outbox_candidate_id",
                schema: "hr",
                table: "email_outbox");

            migrationBuilder.DropIndex(
                name: "IX_email_outbox_employee_id",
                schema: "hr",
                table: "email_outbox");

            migrationBuilder.DropIndex(
                name: "IX_documents_employee_id",
                schema: "hr",
                table: "documents");

            migrationBuilder.DropIndex(
                name: "ix_contracts_candidate_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropIndex(
                name: "IX_contracts_signed_document_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropIndex(
                name: "IX_contracts_unsigned_document_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropIndex(
                name: "IX_contract_template_versions_document_id",
                schema: "hr",
                table: "contract_template_versions");

            migrationBuilder.DropIndex(
                name: "ix_contract_signatures_candidate_id",
                schema: "hr",
                table: "contract_signatures");

            migrationBuilder.DropIndex(
                name: "IX_contract_signatures_signed_document_id",
                schema: "hr",
                table: "contract_signatures");

            migrationBuilder.DropIndex(
                name: "ux_contract_signatures_contract_id",
                schema: "hr",
                table: "contract_signatures");

            migrationBuilder.DropIndex(
                name: "IX_candidates_contract_template_version_id",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropIndex(
                name: "ux_candidates_converted_employee_id",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropIndex(
                name: "IX_candidate_hs_versions_hs_document_version_id",
                schema: "hr",
                table: "candidate_hs_versions");

            migrationBuilder.AddColumn<string>(
                name: "tenant_id",
                schema: "hr",
                table: "sites",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: DefaultTenantId);

            migrationBuilder.AddColumn<string>(
                name: "tenant_id",
                schema: "hr",
                table: "hs_links",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: DefaultTenantId);

            migrationBuilder.AddColumn<string>(
                name: "tenant_id",
                schema: "hr",
                table: "hs_inductions",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: DefaultTenantId);

            migrationBuilder.AddColumn<string>(
                name: "tenant_id",
                schema: "hr",
                table: "hs_documents",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: DefaultTenantId);

            migrationBuilder.AddColumn<string>(
                name: "tenant_id",
                schema: "hr",
                table: "hs_document_versions",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: DefaultTenantId);

            migrationBuilder.AddColumn<string>(
                name: "tenant_id",
                schema: "hr",
                table: "hs_acknowledgements",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: DefaultTenantId);

            migrationBuilder.AddColumn<string>(
                name: "tenant_id",
                schema: "hr",
                table: "employees",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: DefaultTenantId);

            migrationBuilder.AddColumn<string>(
                name: "tenant_id",
                schema: "hr",
                table: "employee_sites",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: DefaultTenantId);

            migrationBuilder.AddColumn<string>(
                name: "tenant_id",
                schema: "hr",
                table: "email_templates",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: DefaultTenantId);

            migrationBuilder.AddColumn<string>(
                name: "tenant_id",
                schema: "hr",
                table: "email_outbox",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: DefaultTenantId);

            migrationBuilder.AddColumn<string>(
                name: "tenant_id",
                schema: "hr",
                table: "documents",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: DefaultTenantId);

            migrationBuilder.AddColumn<string>(
                name: "tenant_id",
                schema: "hr",
                table: "contracts",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: DefaultTenantId);

            migrationBuilder.AddColumn<string>(
                name: "tenant_id",
                schema: "hr",
                table: "contract_templates",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: DefaultTenantId);

            migrationBuilder.AddColumn<string>(
                name: "tenant_id",
                schema: "hr",
                table: "contract_template_versions",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: DefaultTenantId);

            migrationBuilder.AddColumn<string>(
                name: "tenant_id",
                schema: "hr",
                table: "contract_signatures",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: DefaultTenantId);

            migrationBuilder.AddColumn<string>(
                name: "tenant_id",
                schema: "hr",
                table: "candidates",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: DefaultTenantId);

            migrationBuilder.AddColumn<string>(
                name: "tenant_id",
                schema: "hr",
                table: "candidate_hs_versions",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: DefaultTenantId);

            migrationBuilder.AddColumn<string>(
                name: "tenant_id",
                schema: "hr",
                table: "audit_logs",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: DefaultTenantId);

            // Existing rows took the default tenant through the column default; from here on a row must name its tenant.
            foreach (var table in TenantTables)
            {
                migrationBuilder.Sql($"ALTER TABLE hr.{table} ALTER COLUMN tenant_id DROP DEFAULT;");
            }

            // The two expression indexes are raw SQL (see AddSites, AddContractTemplates), so EF does not rebuild them.
            migrationBuilder.Sql("DROP INDEX hr.ix_sites_name_lower;");
            migrationBuilder.Sql("CREATE UNIQUE INDEX ix_sites_name_lower ON hr.sites (tenant_id, lower(name));");
            migrationBuilder.Sql("DROP INDEX hr.ix_contract_templates_title_lower;");
            migrationBuilder.Sql("CREATE UNIQUE INDEX ix_contract_templates_title_lower ON hr.contract_templates (tenant_id, lower(title));");

            migrationBuilder.AddUniqueConstraint(
                name: "ak_sites_tenant_id_id",
                schema: "hr",
                table: "sites",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.AddUniqueConstraint(
                name: "ak_hs_documents_tenant_id_id",
                schema: "hr",
                table: "hs_documents",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.AddUniqueConstraint(
                name: "ak_hs_document_versions_tenant_id_id",
                schema: "hr",
                table: "hs_document_versions",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.AddUniqueConstraint(
                name: "ak_employees_tenant_id_id",
                schema: "hr",
                table: "employees",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.AddUniqueConstraint(
                name: "ak_documents_tenant_id_id",
                schema: "hr",
                table: "documents",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.AddUniqueConstraint(
                name: "ak_contracts_tenant_id_id",
                schema: "hr",
                table: "contracts",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.AddUniqueConstraint(
                name: "ak_contract_templates_tenant_id_id",
                schema: "hr",
                table: "contract_templates",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.AddUniqueConstraint(
                name: "ak_contract_template_versions_tenant_id_id",
                schema: "hr",
                table: "contract_template_versions",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.AddUniqueConstraint(
                name: "ak_candidates_tenant_id_id",
                schema: "hr",
                table: "candidates",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_hs_links_tenant_id_employee_id",
                schema: "hr",
                table: "hs_links",
                columns: new[] { "tenant_id", "employee_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_hs_inductions_tenant_id_document_id",
                schema: "hr",
                table: "hs_inductions",
                columns: new[] { "tenant_id", "document_id" });

            migrationBuilder.CreateIndex(
                name: "ux_hs_inductions_candidate_id",
                schema: "hr",
                table: "hs_inductions",
                columns: new[] { "tenant_id", "candidate_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_hs_documents_tenant_id_current_document_id",
                schema: "hr",
                table: "hs_documents",
                columns: new[] { "tenant_id", "current_document_id" });

            migrationBuilder.CreateIndex(
                name: "IX_hs_document_versions_tenant_id_document_id",
                schema: "hr",
                table: "hs_document_versions",
                columns: new[] { "tenant_id", "document_id" });

            migrationBuilder.CreateIndex(
                name: "IX_hs_document_versions_tenant_id_hs_document_id",
                schema: "hr",
                table: "hs_document_versions",
                columns: new[] { "tenant_id", "hs_document_id" });

            migrationBuilder.CreateIndex(
                name: "IX_hs_acknowledgements_tenant_id_employee_id",
                schema: "hr",
                table: "hs_acknowledgements",
                columns: new[] { "tenant_id", "employee_id" });

            migrationBuilder.CreateIndex(
                name: "IX_hs_acknowledgements_tenant_id_hs_document_id",
                schema: "hr",
                table: "hs_acknowledgements",
                columns: new[] { "tenant_id", "hs_document_id" });

            migrationBuilder.CreateIndex(
                name: "ux_employees_candidate_id",
                schema: "hr",
                table: "employees",
                columns: new[] { "tenant_id", "candidate_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_employees_email_fingerprint",
                schema: "hr",
                table: "employees",
                columns: new[] { "tenant_id", "email_fingerprint" },
                unique: true,
                filter: "email_fingerprint IS NOT NULL AND lifecycle_status <> 'Inactive'");

            migrationBuilder.CreateIndex(
                name: "ux_employees_previous_employee_id",
                schema: "hr",
                table: "employees",
                columns: new[] { "tenant_id", "previous_employee_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_employee_sites_site_id",
                schema: "hr",
                table: "employee_sites",
                columns: new[] { "tenant_id", "site_id" });

            migrationBuilder.CreateIndex(
                name: "IX_employee_sites_tenant_id_employee_id",
                schema: "hr",
                table: "employee_sites",
                columns: new[] { "tenant_id", "employee_id" });

            migrationBuilder.CreateIndex(
                name: "ux_email_templates_key",
                schema: "hr",
                table: "email_templates",
                columns: new[] { "tenant_id", "key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_email_outbox_tenant_id_candidate_id",
                schema: "hr",
                table: "email_outbox",
                columns: new[] { "tenant_id", "candidate_id" });

            migrationBuilder.CreateIndex(
                name: "IX_email_outbox_tenant_id_employee_id",
                schema: "hr",
                table: "email_outbox",
                columns: new[] { "tenant_id", "employee_id" });

            migrationBuilder.CreateIndex(
                name: "IX_documents_tenant_id_candidate_id",
                schema: "hr",
                table: "documents",
                columns: new[] { "tenant_id", "candidate_id" });

            migrationBuilder.CreateIndex(
                name: "IX_documents_tenant_id_employee_id",
                schema: "hr",
                table: "documents",
                columns: new[] { "tenant_id", "employee_id" });

            migrationBuilder.CreateIndex(
                name: "ix_contracts_candidate_id",
                schema: "hr",
                table: "contracts",
                columns: new[] { "tenant_id", "candidate_id" });

            migrationBuilder.CreateIndex(
                name: "IX_contracts_tenant_id_employee_id",
                schema: "hr",
                table: "contracts",
                columns: new[] { "tenant_id", "employee_id" });

            migrationBuilder.CreateIndex(
                name: "IX_contracts_tenant_id_signed_document_id",
                schema: "hr",
                table: "contracts",
                columns: new[] { "tenant_id", "signed_document_id" });

            migrationBuilder.CreateIndex(
                name: "IX_contracts_tenant_id_unsigned_document_id",
                schema: "hr",
                table: "contracts",
                columns: new[] { "tenant_id", "unsigned_document_id" });

            migrationBuilder.CreateIndex(
                name: "IX_contract_template_versions_tenant_id_contract_template_id",
                schema: "hr",
                table: "contract_template_versions",
                columns: new[] { "tenant_id", "contract_template_id" });

            migrationBuilder.CreateIndex(
                name: "IX_contract_template_versions_tenant_id_document_id",
                schema: "hr",
                table: "contract_template_versions",
                columns: new[] { "tenant_id", "document_id" });

            migrationBuilder.CreateIndex(
                name: "ix_contract_signatures_candidate_id",
                schema: "hr",
                table: "contract_signatures",
                columns: new[] { "tenant_id", "candidate_id" });

            migrationBuilder.CreateIndex(
                name: "IX_contract_signatures_tenant_id_signed_document_id",
                schema: "hr",
                table: "contract_signatures",
                columns: new[] { "tenant_id", "signed_document_id" });

            migrationBuilder.CreateIndex(
                name: "ux_contract_signatures_contract_id",
                schema: "hr",
                table: "contract_signatures",
                columns: new[] { "tenant_id", "contract_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_candidates_tenant_id_contract_template_version_id",
                schema: "hr",
                table: "candidates",
                columns: new[] { "tenant_id", "contract_template_version_id" });

            migrationBuilder.CreateIndex(
                name: "ux_candidates_converted_employee_id",
                schema: "hr",
                table: "candidates",
                columns: new[] { "tenant_id", "converted_employee_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_candidate_hs_versions_tenant_id_candidate_id",
                schema: "hr",
                table: "candidate_hs_versions",
                columns: new[] { "tenant_id", "candidate_id" });

            migrationBuilder.CreateIndex(
                name: "IX_candidate_hs_versions_tenant_id_hs_document_version_id",
                schema: "hr",
                table: "candidate_hs_versions",
                columns: new[] { "tenant_id", "hs_document_version_id" });

            migrationBuilder.AddForeignKey(
                name: "FK_candidate_hs_versions_candidates_tenant_id_candidate_id",
                schema: "hr",
                table: "candidate_hs_versions",
                columns: new[] { "tenant_id", "candidate_id" },
                principalSchema: "hr",
                principalTable: "candidates",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_candidate_hs_versions_hs_document_versions_tenant_id_hs_doc~",
                schema: "hr",
                table: "candidate_hs_versions",
                columns: new[] { "tenant_id", "hs_document_version_id" },
                principalSchema: "hr",
                principalTable: "hs_document_versions",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_candidates_contract_template_versions_tenant_id_contract_te~",
                schema: "hr",
                table: "candidates",
                columns: new[] { "tenant_id", "contract_template_version_id" },
                principalSchema: "hr",
                principalTable: "contract_template_versions",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_candidates_employees_tenant_id_converted_employee_id",
                schema: "hr",
                table: "candidates",
                columns: new[] { "tenant_id", "converted_employee_id" },
                principalSchema: "hr",
                principalTable: "employees",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contract_signatures_candidates_tenant_id_candidate_id",
                schema: "hr",
                table: "contract_signatures",
                columns: new[] { "tenant_id", "candidate_id" },
                principalSchema: "hr",
                principalTable: "candidates",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contract_signatures_contracts_tenant_id_contract_id",
                schema: "hr",
                table: "contract_signatures",
                columns: new[] { "tenant_id", "contract_id" },
                principalSchema: "hr",
                principalTable: "contracts",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contract_signatures_documents_tenant_id_signed_document_id",
                schema: "hr",
                table: "contract_signatures",
                columns: new[] { "tenant_id", "signed_document_id" },
                principalSchema: "hr",
                principalTable: "documents",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contract_template_versions_contract_templates_tenant_id_con~",
                schema: "hr",
                table: "contract_template_versions",
                columns: new[] { "tenant_id", "contract_template_id" },
                principalSchema: "hr",
                principalTable: "contract_templates",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contract_template_versions_documents_tenant_id_document_id",
                schema: "hr",
                table: "contract_template_versions",
                columns: new[] { "tenant_id", "document_id" },
                principalSchema: "hr",
                principalTable: "documents",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contracts_candidates_tenant_id_candidate_id",
                schema: "hr",
                table: "contracts",
                columns: new[] { "tenant_id", "candidate_id" },
                principalSchema: "hr",
                principalTable: "candidates",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contracts_documents_tenant_id_signed_document_id",
                schema: "hr",
                table: "contracts",
                columns: new[] { "tenant_id", "signed_document_id" },
                principalSchema: "hr",
                principalTable: "documents",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contracts_documents_tenant_id_unsigned_document_id",
                schema: "hr",
                table: "contracts",
                columns: new[] { "tenant_id", "unsigned_document_id" },
                principalSchema: "hr",
                principalTable: "documents",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contracts_employees_tenant_id_employee_id",
                schema: "hr",
                table: "contracts",
                columns: new[] { "tenant_id", "employee_id" },
                principalSchema: "hr",
                principalTable: "employees",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_documents_candidates_tenant_id_candidate_id",
                schema: "hr",
                table: "documents",
                columns: new[] { "tenant_id", "candidate_id" },
                principalSchema: "hr",
                principalTable: "candidates",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_documents_employees_tenant_id_employee_id",
                schema: "hr",
                table: "documents",
                columns: new[] { "tenant_id", "employee_id" },
                principalSchema: "hr",
                principalTable: "employees",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_email_outbox_candidates_tenant_id_candidate_id",
                schema: "hr",
                table: "email_outbox",
                columns: new[] { "tenant_id", "candidate_id" },
                principalSchema: "hr",
                principalTable: "candidates",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_email_outbox_employees_tenant_id_employee_id",
                schema: "hr",
                table: "email_outbox",
                columns: new[] { "tenant_id", "employee_id" },
                principalSchema: "hr",
                principalTable: "employees",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_employee_sites_employees_tenant_id_employee_id",
                schema: "hr",
                table: "employee_sites",
                columns: new[] { "tenant_id", "employee_id" },
                principalSchema: "hr",
                principalTable: "employees",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_employee_sites_sites_tenant_id_site_id",
                schema: "hr",
                table: "employee_sites",
                columns: new[] { "tenant_id", "site_id" },
                principalSchema: "hr",
                principalTable: "sites",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_employees_candidates_tenant_id_candidate_id",
                schema: "hr",
                table: "employees",
                columns: new[] { "tenant_id", "candidate_id" },
                principalSchema: "hr",
                principalTable: "candidates",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_employees_employees_tenant_id_previous_employee_id",
                schema: "hr",
                table: "employees",
                columns: new[] { "tenant_id", "previous_employee_id" },
                principalSchema: "hr",
                principalTable: "employees",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_hs_acknowledgements_employees_tenant_id_employee_id",
                schema: "hr",
                table: "hs_acknowledgements",
                columns: new[] { "tenant_id", "employee_id" },
                principalSchema: "hr",
                principalTable: "employees",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_hs_acknowledgements_hs_documents_tenant_id_hs_document_id",
                schema: "hr",
                table: "hs_acknowledgements",
                columns: new[] { "tenant_id", "hs_document_id" },
                principalSchema: "hr",
                principalTable: "hs_documents",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_hs_document_versions_documents_tenant_id_document_id",
                schema: "hr",
                table: "hs_document_versions",
                columns: new[] { "tenant_id", "document_id" },
                principalSchema: "hr",
                principalTable: "documents",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_hs_document_versions_hs_documents_tenant_id_hs_document_id",
                schema: "hr",
                table: "hs_document_versions",
                columns: new[] { "tenant_id", "hs_document_id" },
                principalSchema: "hr",
                principalTable: "hs_documents",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_hs_documents_documents_tenant_id_current_document_id",
                schema: "hr",
                table: "hs_documents",
                columns: new[] { "tenant_id", "current_document_id" },
                principalSchema: "hr",
                principalTable: "documents",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_hs_inductions_candidates_tenant_id_candidate_id",
                schema: "hr",
                table: "hs_inductions",
                columns: new[] { "tenant_id", "candidate_id" },
                principalSchema: "hr",
                principalTable: "candidates",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_hs_inductions_documents_tenant_id_document_id",
                schema: "hr",
                table: "hs_inductions",
                columns: new[] { "tenant_id", "document_id" },
                principalSchema: "hr",
                principalTable: "documents",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_hs_links_employees_tenant_id_employee_id",
                schema: "hr",
                table: "hs_links",
                columns: new[] { "tenant_id", "employee_id" },
                principalSchema: "hr",
                principalTable: "employees",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_candidate_hs_versions_candidates_tenant_id_candidate_id",
                schema: "hr",
                table: "candidate_hs_versions");

            migrationBuilder.DropForeignKey(
                name: "FK_candidate_hs_versions_hs_document_versions_tenant_id_hs_doc~",
                schema: "hr",
                table: "candidate_hs_versions");

            migrationBuilder.DropForeignKey(
                name: "FK_candidates_contract_template_versions_tenant_id_contract_te~",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropForeignKey(
                name: "FK_candidates_employees_tenant_id_converted_employee_id",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropForeignKey(
                name: "FK_contract_signatures_candidates_tenant_id_candidate_id",
                schema: "hr",
                table: "contract_signatures");

            migrationBuilder.DropForeignKey(
                name: "FK_contract_signatures_contracts_tenant_id_contract_id",
                schema: "hr",
                table: "contract_signatures");

            migrationBuilder.DropForeignKey(
                name: "FK_contract_signatures_documents_tenant_id_signed_document_id",
                schema: "hr",
                table: "contract_signatures");

            migrationBuilder.DropForeignKey(
                name: "FK_contract_template_versions_contract_templates_tenant_id_con~",
                schema: "hr",
                table: "contract_template_versions");

            migrationBuilder.DropForeignKey(
                name: "FK_contract_template_versions_documents_tenant_id_document_id",
                schema: "hr",
                table: "contract_template_versions");

            migrationBuilder.DropForeignKey(
                name: "FK_contracts_candidates_tenant_id_candidate_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropForeignKey(
                name: "FK_contracts_documents_tenant_id_signed_document_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropForeignKey(
                name: "FK_contracts_documents_tenant_id_unsigned_document_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropForeignKey(
                name: "FK_contracts_employees_tenant_id_employee_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropForeignKey(
                name: "FK_documents_candidates_tenant_id_candidate_id",
                schema: "hr",
                table: "documents");

            migrationBuilder.DropForeignKey(
                name: "FK_documents_employees_tenant_id_employee_id",
                schema: "hr",
                table: "documents");

            migrationBuilder.DropForeignKey(
                name: "FK_email_outbox_candidates_tenant_id_candidate_id",
                schema: "hr",
                table: "email_outbox");

            migrationBuilder.DropForeignKey(
                name: "FK_email_outbox_employees_tenant_id_employee_id",
                schema: "hr",
                table: "email_outbox");

            migrationBuilder.DropForeignKey(
                name: "FK_employee_sites_employees_tenant_id_employee_id",
                schema: "hr",
                table: "employee_sites");

            migrationBuilder.DropForeignKey(
                name: "FK_employee_sites_sites_tenant_id_site_id",
                schema: "hr",
                table: "employee_sites");

            migrationBuilder.DropForeignKey(
                name: "FK_employees_candidates_tenant_id_candidate_id",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropForeignKey(
                name: "FK_employees_employees_tenant_id_previous_employee_id",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropForeignKey(
                name: "FK_hs_acknowledgements_employees_tenant_id_employee_id",
                schema: "hr",
                table: "hs_acknowledgements");

            migrationBuilder.DropForeignKey(
                name: "FK_hs_acknowledgements_hs_documents_tenant_id_hs_document_id",
                schema: "hr",
                table: "hs_acknowledgements");

            migrationBuilder.DropForeignKey(
                name: "FK_hs_document_versions_documents_tenant_id_document_id",
                schema: "hr",
                table: "hs_document_versions");

            migrationBuilder.DropForeignKey(
                name: "FK_hs_document_versions_hs_documents_tenant_id_hs_document_id",
                schema: "hr",
                table: "hs_document_versions");

            migrationBuilder.DropForeignKey(
                name: "FK_hs_documents_documents_tenant_id_current_document_id",
                schema: "hr",
                table: "hs_documents");

            migrationBuilder.DropForeignKey(
                name: "FK_hs_inductions_candidates_tenant_id_candidate_id",
                schema: "hr",
                table: "hs_inductions");

            migrationBuilder.DropForeignKey(
                name: "FK_hs_inductions_documents_tenant_id_document_id",
                schema: "hr",
                table: "hs_inductions");

            migrationBuilder.DropForeignKey(
                name: "FK_hs_links_employees_tenant_id_employee_id",
                schema: "hr",
                table: "hs_links");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_sites_tenant_id_id",
                schema: "hr",
                table: "sites");

            migrationBuilder.DropIndex(
                name: "IX_hs_links_tenant_id_employee_id",
                schema: "hr",
                table: "hs_links");

            migrationBuilder.DropIndex(
                name: "IX_hs_inductions_tenant_id_document_id",
                schema: "hr",
                table: "hs_inductions");

            migrationBuilder.DropIndex(
                name: "ux_hs_inductions_candidate_id",
                schema: "hr",
                table: "hs_inductions");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_hs_documents_tenant_id_id",
                schema: "hr",
                table: "hs_documents");

            migrationBuilder.DropIndex(
                name: "IX_hs_documents_tenant_id_current_document_id",
                schema: "hr",
                table: "hs_documents");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_hs_document_versions_tenant_id_id",
                schema: "hr",
                table: "hs_document_versions");

            migrationBuilder.DropIndex(
                name: "IX_hs_document_versions_tenant_id_document_id",
                schema: "hr",
                table: "hs_document_versions");

            migrationBuilder.DropIndex(
                name: "IX_hs_document_versions_tenant_id_hs_document_id",
                schema: "hr",
                table: "hs_document_versions");

            migrationBuilder.DropIndex(
                name: "IX_hs_acknowledgements_tenant_id_employee_id",
                schema: "hr",
                table: "hs_acknowledgements");

            migrationBuilder.DropIndex(
                name: "IX_hs_acknowledgements_tenant_id_hs_document_id",
                schema: "hr",
                table: "hs_acknowledgements");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_employees_tenant_id_id",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropIndex(
                name: "ux_employees_candidate_id",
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

            migrationBuilder.DropIndex(
                name: "ix_employee_sites_site_id",
                schema: "hr",
                table: "employee_sites");

            migrationBuilder.DropIndex(
                name: "IX_employee_sites_tenant_id_employee_id",
                schema: "hr",
                table: "employee_sites");

            migrationBuilder.DropIndex(
                name: "ux_email_templates_key",
                schema: "hr",
                table: "email_templates");

            migrationBuilder.DropIndex(
                name: "IX_email_outbox_tenant_id_candidate_id",
                schema: "hr",
                table: "email_outbox");

            migrationBuilder.DropIndex(
                name: "IX_email_outbox_tenant_id_employee_id",
                schema: "hr",
                table: "email_outbox");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_documents_tenant_id_id",
                schema: "hr",
                table: "documents");

            migrationBuilder.DropIndex(
                name: "IX_documents_tenant_id_candidate_id",
                schema: "hr",
                table: "documents");

            migrationBuilder.DropIndex(
                name: "IX_documents_tenant_id_employee_id",
                schema: "hr",
                table: "documents");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_contracts_tenant_id_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropIndex(
                name: "ix_contracts_candidate_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropIndex(
                name: "IX_contracts_tenant_id_employee_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropIndex(
                name: "IX_contracts_tenant_id_signed_document_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropIndex(
                name: "IX_contracts_tenant_id_unsigned_document_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_contract_templates_tenant_id_id",
                schema: "hr",
                table: "contract_templates");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_contract_template_versions_tenant_id_id",
                schema: "hr",
                table: "contract_template_versions");

            migrationBuilder.DropIndex(
                name: "IX_contract_template_versions_tenant_id_contract_template_id",
                schema: "hr",
                table: "contract_template_versions");

            migrationBuilder.DropIndex(
                name: "IX_contract_template_versions_tenant_id_document_id",
                schema: "hr",
                table: "contract_template_versions");

            migrationBuilder.DropIndex(
                name: "ix_contract_signatures_candidate_id",
                schema: "hr",
                table: "contract_signatures");

            migrationBuilder.DropIndex(
                name: "IX_contract_signatures_tenant_id_signed_document_id",
                schema: "hr",
                table: "contract_signatures");

            migrationBuilder.DropIndex(
                name: "ux_contract_signatures_contract_id",
                schema: "hr",
                table: "contract_signatures");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_candidates_tenant_id_id",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropIndex(
                name: "IX_candidates_tenant_id_contract_template_version_id",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropIndex(
                name: "ux_candidates_converted_employee_id",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropIndex(
                name: "IX_candidate_hs_versions_tenant_id_candidate_id",
                schema: "hr",
                table: "candidate_hs_versions");

            migrationBuilder.DropIndex(
                name: "IX_candidate_hs_versions_tenant_id_hs_document_version_id",
                schema: "hr",
                table: "candidate_hs_versions");

            // Back to one name per installation: fails when two tenants have used the same name (the Down of this migration is not meant to run once a second tenant exists).
            migrationBuilder.Sql("DROP INDEX hr.ix_sites_name_lower;");
            migrationBuilder.Sql("CREATE UNIQUE INDEX ix_sites_name_lower ON hr.sites (lower(name));");
            migrationBuilder.Sql("DROP INDEX hr.ix_contract_templates_title_lower;");
            migrationBuilder.Sql("CREATE UNIQUE INDEX ix_contract_templates_title_lower ON hr.contract_templates (lower(title));");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "hr",
                table: "sites");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "hr",
                table: "hs_links");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "hr",
                table: "hs_inductions");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "hr",
                table: "hs_documents");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "hr",
                table: "hs_document_versions");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "hr",
                table: "hs_acknowledgements");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "hr",
                table: "employees");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "hr",
                table: "employee_sites");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "hr",
                table: "email_templates");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "hr",
                table: "email_outbox");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "hr",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "hr",
                table: "contract_templates");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "hr",
                table: "contract_template_versions");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "hr",
                table: "contract_signatures");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "hr",
                table: "candidate_hs_versions");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                schema: "hr",
                table: "audit_logs");

            migrationBuilder.CreateIndex(
                name: "IX_hs_inductions_document_id",
                schema: "hr",
                table: "hs_inductions",
                column: "document_id");

            migrationBuilder.CreateIndex(
                name: "ux_hs_inductions_candidate_id",
                schema: "hr",
                table: "hs_inductions",
                column: "candidate_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_hs_documents_current_document_id",
                schema: "hr",
                table: "hs_documents",
                column: "current_document_id");

            migrationBuilder.CreateIndex(
                name: "IX_hs_document_versions_document_id",
                schema: "hr",
                table: "hs_document_versions",
                column: "document_id");

            migrationBuilder.CreateIndex(
                name: "ux_employees_candidate_id",
                schema: "hr",
                table: "employees",
                column: "candidate_id",
                unique: true);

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

            migrationBuilder.CreateIndex(
                name: "ix_employee_sites_site_id",
                schema: "hr",
                table: "employee_sites",
                column: "site_id");

            migrationBuilder.CreateIndex(
                name: "ux_email_templates_key",
                schema: "hr",
                table: "email_templates",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_email_outbox_candidate_id",
                schema: "hr",
                table: "email_outbox",
                column: "candidate_id");

            migrationBuilder.CreateIndex(
                name: "IX_email_outbox_employee_id",
                schema: "hr",
                table: "email_outbox",
                column: "employee_id");

            migrationBuilder.CreateIndex(
                name: "IX_documents_employee_id",
                schema: "hr",
                table: "documents",
                column: "employee_id");

            migrationBuilder.CreateIndex(
                name: "ix_contracts_candidate_id",
                schema: "hr",
                table: "contracts",
                column: "candidate_id");

            migrationBuilder.CreateIndex(
                name: "IX_contracts_signed_document_id",
                schema: "hr",
                table: "contracts",
                column: "signed_document_id");

            migrationBuilder.CreateIndex(
                name: "IX_contracts_unsigned_document_id",
                schema: "hr",
                table: "contracts",
                column: "unsigned_document_id");

            migrationBuilder.CreateIndex(
                name: "IX_contract_template_versions_document_id",
                schema: "hr",
                table: "contract_template_versions",
                column: "document_id");

            migrationBuilder.CreateIndex(
                name: "ix_contract_signatures_candidate_id",
                schema: "hr",
                table: "contract_signatures",
                column: "candidate_id");

            migrationBuilder.CreateIndex(
                name: "IX_contract_signatures_signed_document_id",
                schema: "hr",
                table: "contract_signatures",
                column: "signed_document_id");

            migrationBuilder.CreateIndex(
                name: "ux_contract_signatures_contract_id",
                schema: "hr",
                table: "contract_signatures",
                column: "contract_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_candidates_contract_template_version_id",
                schema: "hr",
                table: "candidates",
                column: "contract_template_version_id");

            migrationBuilder.CreateIndex(
                name: "ux_candidates_converted_employee_id",
                schema: "hr",
                table: "candidates",
                column: "converted_employee_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_candidate_hs_versions_hs_document_version_id",
                schema: "hr",
                table: "candidate_hs_versions",
                column: "hs_document_version_id");

            migrationBuilder.AddForeignKey(
                name: "FK_candidate_hs_versions_candidates_candidate_id",
                schema: "hr",
                table: "candidate_hs_versions",
                column: "candidate_id",
                principalSchema: "hr",
                principalTable: "candidates",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_candidate_hs_versions_hs_document_versions_hs_document_vers~",
                schema: "hr",
                table: "candidate_hs_versions",
                column: "hs_document_version_id",
                principalSchema: "hr",
                principalTable: "hs_document_versions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_candidates_contract_template_versions_contract_template_ver~",
                schema: "hr",
                table: "candidates",
                column: "contract_template_version_id",
                principalSchema: "hr",
                principalTable: "contract_template_versions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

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
                name: "FK_contract_signatures_candidates_candidate_id",
                schema: "hr",
                table: "contract_signatures",
                column: "candidate_id",
                principalSchema: "hr",
                principalTable: "candidates",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contract_signatures_contracts_contract_id",
                schema: "hr",
                table: "contract_signatures",
                column: "contract_id",
                principalSchema: "hr",
                principalTable: "contracts",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contract_signatures_documents_signed_document_id",
                schema: "hr",
                table: "contract_signatures",
                column: "signed_document_id",
                principalSchema: "hr",
                principalTable: "documents",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contract_template_versions_contract_templates_contract_temp~",
                schema: "hr",
                table: "contract_template_versions",
                column: "contract_template_id",
                principalSchema: "hr",
                principalTable: "contract_templates",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contract_template_versions_documents_document_id",
                schema: "hr",
                table: "contract_template_versions",
                column: "document_id",
                principalSchema: "hr",
                principalTable: "documents",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contracts_candidates_candidate_id",
                schema: "hr",
                table: "contracts",
                column: "candidate_id",
                principalSchema: "hr",
                principalTable: "candidates",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contracts_documents_signed_document_id",
                schema: "hr",
                table: "contracts",
                column: "signed_document_id",
                principalSchema: "hr",
                principalTable: "documents",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contracts_documents_unsigned_document_id",
                schema: "hr",
                table: "contracts",
                column: "unsigned_document_id",
                principalSchema: "hr",
                principalTable: "documents",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contracts_employees_employee_id",
                schema: "hr",
                table: "contracts",
                column: "employee_id",
                principalSchema: "hr",
                principalTable: "employees",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_documents_candidates_candidate_id",
                schema: "hr",
                table: "documents",
                column: "candidate_id",
                principalSchema: "hr",
                principalTable: "candidates",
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

            migrationBuilder.AddForeignKey(
                name: "FK_email_outbox_candidates_candidate_id",
                schema: "hr",
                table: "email_outbox",
                column: "candidate_id",
                principalSchema: "hr",
                principalTable: "candidates",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_email_outbox_employees_employee_id",
                schema: "hr",
                table: "email_outbox",
                column: "employee_id",
                principalSchema: "hr",
                principalTable: "employees",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_employee_sites_employees_employee_id",
                schema: "hr",
                table: "employee_sites",
                column: "employee_id",
                principalSchema: "hr",
                principalTable: "employees",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_employee_sites_sites_site_id",
                schema: "hr",
                table: "employee_sites",
                column: "site_id",
                principalSchema: "hr",
                principalTable: "sites",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_employees_candidates_candidate_id",
                schema: "hr",
                table: "employees",
                column: "candidate_id",
                principalSchema: "hr",
                principalTable: "candidates",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_employees_employees_previous_employee_id",
                schema: "hr",
                table: "employees",
                column: "previous_employee_id",
                principalSchema: "hr",
                principalTable: "employees",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_hs_acknowledgements_employees_employee_id",
                schema: "hr",
                table: "hs_acknowledgements",
                column: "employee_id",
                principalSchema: "hr",
                principalTable: "employees",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_hs_acknowledgements_hs_documents_hs_document_id",
                schema: "hr",
                table: "hs_acknowledgements",
                column: "hs_document_id",
                principalSchema: "hr",
                principalTable: "hs_documents",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_hs_document_versions_documents_document_id",
                schema: "hr",
                table: "hs_document_versions",
                column: "document_id",
                principalSchema: "hr",
                principalTable: "documents",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_hs_document_versions_hs_documents_hs_document_id",
                schema: "hr",
                table: "hs_document_versions",
                column: "hs_document_id",
                principalSchema: "hr",
                principalTable: "hs_documents",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_hs_documents_documents_current_document_id",
                schema: "hr",
                table: "hs_documents",
                column: "current_document_id",
                principalSchema: "hr",
                principalTable: "documents",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_hs_inductions_candidates_candidate_id",
                schema: "hr",
                table: "hs_inductions",
                column: "candidate_id",
                principalSchema: "hr",
                principalTable: "candidates",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_hs_inductions_documents_document_id",
                schema: "hr",
                table: "hs_inductions",
                column: "document_id",
                principalSchema: "hr",
                principalTable: "documents",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_hs_links_employees_employee_id",
                schema: "hr",
                table: "hs_links",
                column: "employee_id",
                principalSchema: "hr",
                principalTable: "employees",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
