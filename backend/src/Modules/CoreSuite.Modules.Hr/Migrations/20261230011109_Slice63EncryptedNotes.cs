using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Hr.Migrations
{
    /// <summary>
    /// The encrypted columns of slice 63. <c>review_note</c> is no longer mapped but stays: it is emptied at start-up
    /// (<c>NoteEncryption</c>), where the key is. A later migration that drops it must refuse while a value is left.
    /// </summary>
    public partial class Slice63EncryptedNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "review_note_encrypted",
                schema: "hr",
                table: "candidates",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "reason_encrypted",
                schema: "hr",
                table: "audit_logs",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Dropping the columns would lose the notes: their plain values are gone, and SQL cannot decrypt.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM hr.candidates WHERE review_note_encrypted IS NOT NULL)
                        OR EXISTS (SELECT 1 FROM hr.audit_logs WHERE reason_encrypted IS NOT NULL) THEN
                        RAISE EXCEPTION 'hr has encrypted notes: this migration cannot be undone. Restore the backup from before it.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropColumn(
                name: "review_note_encrypted",
                schema: "hr",
                table: "candidates");

            migrationBuilder.DropColumn(
                name: "reason_encrypted",
                schema: "hr",
                table: "audit_logs");
        }
    }
}
