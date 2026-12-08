using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <inheritdoc />
    public partial class AddHsQuiz : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "quiz_questions",
                schema: "hr",
                table: "hs_document_versions",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "source_format",
                schema: "hr",
                table: "hs_document_versions",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "Pdf");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "quiz_questions",
                schema: "hr",
                table: "hs_document_versions");

            migrationBuilder.DropColumn(
                name: "source_format",
                schema: "hr",
                table: "hs_document_versions");
        }
    }
}
