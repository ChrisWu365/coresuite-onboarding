using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <inheritdoc />
    public partial class AddDocumentOwners : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Hand-written data clean-up. This release changes the format of the encrypted candidate columns:
            // every ciphertext is now bound to its table, column and row (AES-GCM associated data). Rows written
            // before it have no associated data and can no longer be decrypted; a single one would make every
            // read of the candidate list fail. Plan decision of 2026-12-03: no candidate row of the previous
            // release has to survive (there was no UI to create real ones), so they are removed together with
            // their audit history instead of being re-encrypted. Nothing references them yet: documents get
            // their candidate_id column only below.
            migrationBuilder.Sql("DELETE FROM hr.audit_logs WHERE entity_type = 'Candidate';");
            migrationBuilder.Sql("DELETE FROM hr.candidates;");

            migrationBuilder.AddColumn<Guid>(
                name: "candidate_id",
                schema: "hr",
                table: "documents",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "employee_id",
                schema: "hr",
                table: "documents",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_documents_candidate_id_document_type_id",
                schema: "hr",
                table: "documents",
                columns: new[] { "candidate_id", "document_type_id" },
                unique: true,
                filter: "candidate_id IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_documents_candidates_candidate_id",
                schema: "hr",
                table: "documents",
                column: "candidate_id",
                principalSchema: "hr",
                principalTable: "candidates",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Schema only: the candidate and audit rows deleted by Up cannot be restored.
            migrationBuilder.DropForeignKey(
                name: "FK_documents_candidates_candidate_id",
                schema: "hr",
                table: "documents");

            migrationBuilder.DropIndex(
                name: "ux_documents_candidate_id_document_type_id",
                schema: "hr",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "candidate_id",
                schema: "hr",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "employee_id",
                schema: "hr",
                table: "documents");
        }
    }
}
