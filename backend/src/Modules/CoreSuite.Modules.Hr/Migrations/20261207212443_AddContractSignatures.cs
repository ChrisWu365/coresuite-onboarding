using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <inheritdoc />
    public partial class AddContractSignatures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "contract_signatures",
                schema: "hr",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    contract_id = table.Column<Guid>(type: "uuid", nullable: false),
                    candidate_id = table.Column<Guid>(type: "uuid", nullable: false),
                    signed_document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    signed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ip_address = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: false),
                    user_agent = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    consent_given = table.Column<bool>(type: "boolean", nullable: false),
                    method = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    typed_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    unsigned_sha256 = table.Column<string>(type: "char(64)", nullable: false),
                    signed_sha256 = table.Column<string>(type: "char(64)", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_contract_signatures", x => x.id);
                    table.CheckConstraint("ck_contract_signatures_consent_given", "consent_given");
                    table.ForeignKey(
                        name: "FK_contract_signatures_candidates_candidate_id",
                        column: x => x.candidate_id,
                        principalSchema: "hr",
                        principalTable: "candidates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_contract_signatures_contracts_contract_id",
                        column: x => x.contract_id,
                        principalSchema: "hr",
                        principalTable: "contracts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_contract_signatures_documents_signed_document_id",
                        column: x => x.signed_document_id,
                        principalSchema: "hr",
                        principalTable: "documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "contract_signatures",
                schema: "hr");
        }
    }
}
