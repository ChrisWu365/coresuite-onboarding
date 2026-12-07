using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <inheritdoc />
    public partial class OnboardingStateMachine : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "employee_id",
                schema: "hr",
                table: "contracts",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "candidate_id",
                schema: "hr",
                table: "contracts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "contract_template_version_id",
                schema: "hr",
                table: "candidates",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "require_review_before_contract",
                schema: "hr",
                table: "candidates",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "start_date",
                schema: "hr",
                table: "candidates",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "candidate_hs_versions",
                schema: "hr",
                columns: table => new
                {
                    candidate_id = table.Column<Guid>(type: "uuid", nullable: false),
                    hs_document_version_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_candidate_hs_versions", x => new { x.candidate_id, x.hs_document_version_id });
                    table.ForeignKey(
                        name: "FK_candidate_hs_versions_candidates_candidate_id",
                        column: x => x.candidate_id,
                        principalSchema: "hr",
                        principalTable: "candidates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_candidate_hs_versions_hs_document_versions_hs_document_vers~",
                        column: x => x.hs_document_version_id,
                        principalSchema: "hr",
                        principalTable: "hs_document_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_contracts_candidate_id",
                schema: "hr",
                table: "contracts",
                column: "candidate_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_contracts_has_owner",
                schema: "hr",
                table: "contracts",
                sql: "employee_id IS NOT NULL OR candidate_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_candidates_contract_template_version_id",
                schema: "hr",
                table: "candidates",
                column: "contract_template_version_id");

            migrationBuilder.CreateIndex(
                name: "IX_candidate_hs_versions_hs_document_version_id",
                schema: "hr",
                table: "candidate_hs_versions",
                column: "hs_document_version_id");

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
                name: "FK_contracts_candidates_candidate_id",
                schema: "hr",
                table: "contracts",
                column: "candidate_id",
                principalSchema: "hr",
                principalTable: "candidates",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // Status rewrite (destructive: the old status names are gone from candidates; audit rows keep them as written).
            // Each statement matches old names only and no new name equals an old one a later statement matches, so the
            // order cannot make one rewrite the output of another. A migrated PendingReview candidate has no locked
            // template and no start date: the review supplies them (Candidate.NeedsReview; approval locks the template then).
            migrationBuilder.Sql(
                """
                UPDATE hr.candidates SET status = 'Invited' WHERE status IN ('Draft', 'ChangesRequested');
                UPDATE hr.candidates SET status = 'PendingReview', require_review_before_contract = true WHERE status IN ('Submitted', 'PendingReview');
                UPDATE hr.candidates SET status = 'Active' WHERE status = 'Approved' AND converted_employee_id IS NOT NULL;
                UPDATE hr.candidates SET status = 'ReadyForActivation' WHERE status = 'Approved' AND converted_employee_id IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Best-effort return to the old status names. Agreements generated for candidates have no old equivalent and
            // are removed (their PDFs stay as the candidates' documents).
            migrationBuilder.Sql(
                """
                DELETE FROM hr.contracts WHERE employee_id IS NULL;
                UPDATE hr.candidates SET status = 'Draft' WHERE status = 'Invited';
                UPDATE hr.candidates SET status = 'Submitted' WHERE status = 'DetailsSubmitted';
                UPDATE hr.candidates SET status = 'Approved' WHERE status IN ('ContractReady', 'ContractSigned', 'ReadyForActivation', 'Active');
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_candidates_contract_template_versions_contract_template_ver~",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropForeignKey(
                name: "FK_contracts_candidates_candidate_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropTable(
                name: "candidate_hs_versions",
                schema: "hr");

            migrationBuilder.DropIndex(
                name: "ix_contracts_candidate_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_contracts_has_owner",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropIndex(
                name: "IX_candidates_contract_template_version_id",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "candidate_id",
                schema: "hr",
                table: "contracts");

            migrationBuilder.DropColumn(
                name: "contract_template_version_id",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "require_review_before_contract",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "start_date",
                schema: "hr",
                table: "candidates");

            migrationBuilder.AlterColumn<Guid>(
                name: "employee_id",
                schema: "hr",
                table: "contracts",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
