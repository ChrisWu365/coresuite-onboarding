using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <summary>
    /// Data only (Slice 42, AC-34.22): the predefined Default layout of every tenant that never edited it signs off with the
    /// <c>{{CompanyName}}</c> placeholder instead of "The HR team". Edited layouts keep their wording. Run by the table owner,
    /// which row-level security does not apply to, so every tenant's row is reached. Down restores the wording for the same rows.
    /// </summary>
    public partial class Slice42CompanyNameSignOff : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql("UPDATE hr.email_templates SET body = replace(body, 'The HR team', '{{CompanyName}}') WHERE key = 'Default' AND edited_at IS NULL;");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            migrationBuilder.Sql("UPDATE hr.email_templates SET body = replace(body, '{{CompanyName}}', 'The HR team') WHERE key = 'Default' AND edited_at IS NULL;");
    }
}
