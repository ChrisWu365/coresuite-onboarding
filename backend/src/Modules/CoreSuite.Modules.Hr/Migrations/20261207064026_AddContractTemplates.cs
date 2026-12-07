using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <inheritdoc />
    public partial class AddContractTemplates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "contract_templates",
                schema: "hr",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    current_version = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_contract_templates", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "contract_template_versions",
                schema: "hr",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    contract_template_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    published_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_contract_template_versions", x => x.id);
                    table.ForeignKey(
                        name: "FK_contract_template_versions_contract_templates_contract_temp~",
                        column: x => x.contract_template_id,
                        principalSchema: "hr",
                        principalTable: "contract_templates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_contract_template_versions_documents_document_id",
                        column: x => x.document_id,
                        principalSchema: "hr",
                        principalTable: "documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "hr",
                table: "document_types",
                columns: new[] { "id", "code", "name" },
                values: new object[] { (short)9, "ContractTemplates", "Contract templates" });

            // Case-insensitive unique title: an expression index EF Core cannot model (see ContractTemplateConfiguration.UniqueTitleIndex).
            migrationBuilder.Sql("CREATE UNIQUE INDEX ix_contract_templates_title_lower ON hr.contract_templates (lower(title));");

            migrationBuilder.CreateIndex(
                name: "IX_contract_template_versions_document_id",
                schema: "hr",
                table: "contract_template_versions",
                column: "document_id");

            migrationBuilder.CreateIndex(
                name: "ux_contract_template_versions_contract_template_id_version",
                schema: "hr",
                table: "contract_template_versions",
                columns: new[] { "contract_template_id", "version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "contract_template_versions",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "contract_templates",
                schema: "hr");

            // Uploaded template files are documents of type 9; they reference the type row.
            migrationBuilder.Sql("DELETE FROM hr.documents WHERE document_type_id = 9;");

            migrationBuilder.DeleteData(
                schema: "hr",
                table: "document_types",
                keyColumn: "id",
                keyValue: (short)9);
        }
    }
}
