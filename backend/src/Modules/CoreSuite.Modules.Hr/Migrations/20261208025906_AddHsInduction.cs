using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <inheritdoc />
    public partial class AddHsInduction : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "employee_id",
                schema: "hr",
                table: "email_outbox",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "candidate_id",
                schema: "hr",
                table: "email_outbox",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "completed_at",
                schema: "hr",
                table: "candidate_hs_versions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "completion",
                schema: "hr",
                table: "candidate_hs_versions",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "quiz_attempts",
                schema: "hr",
                table: "candidate_hs_versions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "hs_inductions",
                schema: "hr",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    candidate_id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    signed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    signed_at_nz = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ip_address = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: false),
                    user_agent = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    method = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    typed_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    pdf_sha256 = table.Column<string>(type: "char(64)", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hs_inductions", x => x.id);
                    table.ForeignKey(
                        name: "FK_hs_inductions_candidates_candidate_id",
                        column: x => x.candidate_id,
                        principalSchema: "hr",
                        principalTable: "candidates",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_hs_inductions_documents_document_id",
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
                values: new object[] { (short)10, "HsAcknowledgements", "H&S acknowledgement" });

            migrationBuilder.CreateIndex(
                name: "IX_email_outbox_candidate_id",
                schema: "hr",
                table: "email_outbox",
                column: "candidate_id");

            migrationBuilder.CreateIndex(
                name: "ux_email_outbox_pending_kind_candidate",
                schema: "hr",
                table: "email_outbox",
                columns: new[] { "kind", "candidate_id" },
                unique: true,
                filter: "status = 'Pending'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_email_outbox_one_recipient",
                schema: "hr",
                table: "email_outbox",
                sql: "(employee_id IS NULL) <> (candidate_id IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_candidate_hs_versions_completion_pair",
                schema: "hr",
                table: "candidate_hs_versions",
                sql: "(completed_at IS NULL) = (completion IS NULL)");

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

            migrationBuilder.AddForeignKey(
                name: "FK_email_outbox_candidates_candidate_id",
                schema: "hr",
                table: "email_outbox",
                column: "candidate_id",
                principalSchema: "hr",
                principalTable: "candidates",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_email_outbox_candidates_candidate_id",
                schema: "hr",
                table: "email_outbox");

            migrationBuilder.DropTable(
                name: "hs_inductions",
                schema: "hr");

            migrationBuilder.DropIndex(
                name: "IX_email_outbox_candidate_id",
                schema: "hr",
                table: "email_outbox");

            migrationBuilder.DropIndex(
                name: "ux_email_outbox_pending_kind_candidate",
                schema: "hr",
                table: "email_outbox");

            migrationBuilder.DropCheckConstraint(
                name: "ck_email_outbox_one_recipient",
                schema: "hr",
                table: "email_outbox");

            migrationBuilder.DropCheckConstraint(
                name: "ck_candidate_hs_versions_completion_pair",
                schema: "hr",
                table: "candidate_hs_versions");

            migrationBuilder.DeleteData(
                schema: "hr",
                table: "document_types",
                keyColumn: "id",
                keyValue: (short)10);

            migrationBuilder.DropColumn(
                name: "candidate_id",
                schema: "hr",
                table: "email_outbox");

            migrationBuilder.DropColumn(
                name: "completed_at",
                schema: "hr",
                table: "candidate_hs_versions");

            migrationBuilder.DropColumn(
                name: "completion",
                schema: "hr",
                table: "candidate_hs_versions");

            migrationBuilder.DropColumn(
                name: "quiz_attempts",
                schema: "hr",
                table: "candidate_hs_versions");

            migrationBuilder.AlterColumn<Guid>(
                name: "employee_id",
                schema: "hr",
                table: "email_outbox",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
