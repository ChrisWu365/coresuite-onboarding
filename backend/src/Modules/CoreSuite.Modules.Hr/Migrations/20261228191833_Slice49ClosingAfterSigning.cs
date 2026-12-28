using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <inheritdoc />
    public partial class Slice49ClosingAfterSigning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "closing_outcome",
                schema: "hr",
                table: "candidates",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "unmet_condition",
                schema: "hr",
                table: "candidates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "withdrew_by",
                schema: "hr",
                table: "candidates",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "withdrew_on",
                schema: "hr",
                table: "candidates",
                type: "date",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_candidates_closing_fields",
                schema: "hr",
                table: "candidates",
                sql: "CASE COALESCE(closing_outcome, '')\n    WHEN '' THEN withdrew_on IS NULL AND withdrew_by IS NULL AND unmet_condition IS NULL\n    WHEN 'Withdrew' THEN withdrew_on IS NOT NULL AND withdrew_by IS NOT NULL AND unmet_condition IS NULL\n    WHEN 'ConditionNotMet' THEN withdrew_on IS NULL AND withdrew_by IS NULL AND unmet_condition IS NOT NULL\n    WHEN 'EnteredInError' THEN withdrew_on IS NULL AND withdrew_by IS NULL AND unmet_condition IS NULL\n    ELSE FALSE\nEND");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_candidates_closing_fields",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "closing_outcome",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "unmet_condition",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "withdrew_by",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "withdrew_on",
                schema: "hr",
                table: "candidates");
        }
    }
}
