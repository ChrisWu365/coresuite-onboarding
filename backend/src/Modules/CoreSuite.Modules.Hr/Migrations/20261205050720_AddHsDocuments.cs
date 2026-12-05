using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <inheritdoc />
    public partial class AddHsDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "hs_documents",
                schema: "hr",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    is_mandatory = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    current_version = table.Column<int>(type: "integer", nullable: false),
                    current_document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hs_documents", x => x.id);
                    table.ForeignKey(
                        name: "FK_hs_documents_documents_current_document_id",
                        column: x => x.current_document_id,
                        principalSchema: "hr",
                        principalTable: "documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "hs_document_versions",
                schema: "hr",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    hs_document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    document_id = table.Column<Guid>(type: "uuid", nullable: false),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hs_document_versions", x => x.id);
                    table.ForeignKey(
                        name: "FK_hs_document_versions_documents_document_id",
                        column: x => x.document_id,
                        principalSchema: "hr",
                        principalTable: "documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_hs_document_versions_hs_documents_hs_document_id",
                        column: x => x.hs_document_id,
                        principalSchema: "hr",
                        principalTable: "hs_documents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_hs_document_versions_document_id",
                schema: "hr",
                table: "hs_document_versions",
                column: "document_id");

            migrationBuilder.CreateIndex(
                name: "ux_hs_document_versions_hs_document_id_version",
                schema: "hr",
                table: "hs_document_versions",
                columns: new[] { "hs_document_id", "version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_hs_documents_current_document_id",
                schema: "hr",
                table: "hs_documents",
                column: "current_document_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "hs_document_versions",
                schema: "hr");

            migrationBuilder.DropTable(
                name: "hs_documents",
                schema: "hr");
        }
    }
}
