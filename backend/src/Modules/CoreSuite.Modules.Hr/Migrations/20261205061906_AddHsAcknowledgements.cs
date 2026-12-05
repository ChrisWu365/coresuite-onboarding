using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <inheritdoc />
    public partial class AddHsAcknowledgements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "hs_acknowledgements",
                schema: "hr",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    hs_document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    document_version = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    assigned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    acknowledged_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    acknowledged_by_user_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hs_acknowledgements", x => x.id);
                    table.CheckConstraint("ck_hs_acknowledgements_acknowledged_has_time", "status <> 'Acknowledged' OR acknowledged_at IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_hs_acknowledgements_employees_employee_id",
                        column: x => x.employee_id,
                        principalSchema: "hr",
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_hs_acknowledgements_hs_documents_hs_document_id",
                        column: x => x.hs_document_id,
                        principalSchema: "hr",
                        principalTable: "hs_documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_hs_acknowledgements_document_version_status",
                schema: "hr",
                table: "hs_acknowledgements",
                columns: new[] { "hs_document_id", "document_version", "status" });

            migrationBuilder.CreateIndex(
                name: "ux_hs_acknowledgements_employee_document_version",
                schema: "hr",
                table: "hs_acknowledgements",
                columns: new[] { "employee_id", "hs_document_id", "document_version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "hs_acknowledgements",
                schema: "hr");
        }
    }
}
