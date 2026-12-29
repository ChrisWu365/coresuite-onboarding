using System;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoreSuite.Modules.Identity.Migrations
{
    /// <summary>
    /// Deleting a company that has left (Slice 60): the request and proof table with its trigger, and the two functions that let the
    /// application role delete exactly one company that is due. Every function runs with a fixed search path and names every
    /// schema. Nothing existing is deleted or rewritten.
    /// </summary>
    public partial class Slice60TenantDeletion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "status_before_leaving",
                schema: "identity",
                table: "tenants",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "tenant_deletions",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    reason = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    requested_by = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    held_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, defaultValueSql: "NULL"),
                    reminded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, defaultValueSql: "NULL"),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Scheduled"),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, defaultValueSql: "NULL"),
                    cancelled_by = table.Column<Guid>(type: "uuid", nullable: true, defaultValueSql: "NULL"),
                    rows_deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, defaultValueSql: "NULL"),
                    row_counts = table.Column<string>(type: "jsonb", nullable: true, defaultValueSql: "NULL"),
                    file_count = table.Column<int>(type: "integer", nullable: true, defaultValueSql: "NULL"),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true, defaultValueSql: "NULL")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenant_deletions", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ux_tenant_deletions_scheduled",
                schema: "identity",
                table: "tenant_deletions",
                column: "tenant_id",
                unique: true,
                filter: "status = 'Scheduled'");

            migrationBuilder.Sql("""
                CREATE FUNCTION identity.guard_tenant_deletion()
                RETURNS trigger
                LANGUAGE plpgsql
                SET search_path = pg_catalog, pg_temp
                AS $$
                DECLARE
                    cancels boolean := OLD.status = 'Scheduled' AND NEW.status = 'Cancelled';
                    deletes boolean := OLD.status = 'Scheduled' AND NEW.status = 'DeletingFiles';
                    completes boolean := OLD.status = 'DeletingFiles' AND NEW.status = 'Completed';
                BEGIN
                    IF OLD.status IN ('Cancelled', 'Completed') THEN
                        RAISE EXCEPTION 'A cancelled or completed deletion never changes.';
                    END IF;
                    IF (NEW.id, NEW.tenant_id, NEW.reason, NEW.requested_by, NEW.requested_at)
                        IS DISTINCT FROM (OLD.id, OLD.tenant_id, OLD.reason, OLD.requested_by, OLD.requested_at) THEN
                        RAISE EXCEPTION 'What was requested never changes.';
                    END IF;
                    IF NEW.status IS DISTINCT FROM OLD.status AND NOT (cancels OR deletes OR completes) THEN
                        RAISE EXCEPTION 'A deletion cannot move from % to %.', OLD.status, NEW.status;
                    END IF;
                    IF deletes AND EXISTS (SELECT 1 FROM identity.tenants t WHERE t.id = OLD.tenant_id) THEN
                        RAISE EXCEPTION 'The company still exists.';
                    END IF;
                    IF NOT cancels AND (NEW.cancelled_at, NEW.cancelled_by) IS DISTINCT FROM (OLD.cancelled_at, OLD.cancelled_by) THEN
                        RAISE EXCEPTION 'The cancellation is written only when cancelling.';
                    END IF;
                    IF NOT deletes AND (NEW.rows_deleted_at, NEW.row_counts, NEW.file_count)
                        IS DISTINCT FROM (OLD.rows_deleted_at, OLD.row_counts, OLD.file_count) THEN
                        RAISE EXCEPTION 'The numbers are written only when the rows are deleted.';
                    END IF;
                    IF NOT completes AND NEW.completed_at IS DISTINCT FROM OLD.completed_at THEN
                        RAISE EXCEPTION 'The completion is written only when completing.';
                    END IF;
                    RETURN NEW;
                END
                $$;

                CREATE TRIGGER tenant_deletions_guard BEFORE UPDATE ON identity.tenant_deletions
                    FOR EACH ROW EXECUTE FUNCTION identity.guard_tenant_deletion();
                """);

            migrationBuilder.Sql($"""
                CREATE FUNCTION identity.tenant_deletion_due(p_tenant_id text)
                RETURNS boolean
                LANGUAGE sql
                STABLE
                SECURITY DEFINER
                SET search_path = pg_catalog, pg_temp
                AS $$
                    SELECT p_tenant_id <> '{DefaultTenant.Id}' AND EXISTS (
                        SELECT 1
                        FROM identity.tenants t
                        JOIN identity.tenant_deletions d ON d.tenant_id = t.id
                        WHERE t.id = p_tenant_id AND t.status = 'Leaving'
                          AND d.status = 'Scheduled' AND d.held_at IS NULL
                          AND d.requested_at + interval '2160 hours' <= now())
                $$;
                """);

            migrationBuilder.Sql("""
                CREATE FUNCTION identity.delete_due_tenant(p_tenant_id text)
                RETURNS TABLE (table_name text, row_count bigint)
                LANGUAGE plpgsql
                SECURITY DEFINER
                SET search_path = pg_catalog, pg_temp
                AS $$
                DECLARE
                    candidates uuid[];
                    doomed uuid[];
                    account_logs bigint;
                BEGIN
                    IF identity.tenant_deletion_due(p_tenant_id) IS NOT TRUE THEN
                        RAISE EXCEPTION 'The company is not due for deletion.';
                    END IF;

                    -- Who belonged to the company, now or earlier.
                    candidates := ARRAY(
                        SELECT m.user_id FROM identity.tenant_members m WHERE m.tenant_id = p_tenant_id
                        UNION
                        SELECT a.subject_id FROM identity.audit_logs a
                        WHERE a.tenant_id = p_tenant_id AND a.action IN ('MemberRemoved', 'MemberLeft') AND a.subject_id IS NOT NULL);

                    -- Lock the accounts that nothing else needs, in id order, then ask again in a new statement: it sees a membership
                    -- that was being added while the lock was waited for.
                    doomed := ARRAY(
                        SELECT u."Id" FROM identity."AspNetUsers" u
                        WHERE u."Id" IN (SELECT c.id FROM unnest(candidates) AS c (id)
                            WHERE NOT EXISTS (SELECT 1 FROM identity.platform_admins p WHERE p.user_id = c.id)
                              AND NOT EXISTS (SELECT 1 FROM identity.tenant_members m WHERE m.user_id = c.id AND m.tenant_id <> p_tenant_id)
                              AND NOT EXISTS (SELECT 1 FROM identity.audit_logs a
                                  WHERE a.tenant_id <> p_tenant_id AND (a.user_id = c.id OR a.subject_id = c.id)))
                        ORDER BY u."Id"
                        FOR UPDATE);
                    doomed := ARRAY(
                        SELECT c.id FROM unnest(doomed) AS c (id)
                        WHERE NOT EXISTS (SELECT 1 FROM identity.platform_admins p WHERE p.user_id = c.id)
                              AND NOT EXISTS (SELECT 1 FROM identity.tenant_members m WHERE m.user_id = c.id AND m.tenant_id <> p_tenant_id)
                              AND NOT EXISTS (SELECT 1 FROM identity.audit_logs a
                                  WHERE a.tenant_id <> p_tenant_id AND (a.user_id = c.id OR a.subject_id = c.id)));

                    DELETE FROM identity.tenant_members m WHERE m.tenant_id = p_tenant_id;
                    GET DIAGNOSTICS row_count = ROW_COUNT;
                    table_name := 'identity.tenant_members';
                    RETURN NEXT;

                    DELETE FROM identity.tenant_invitations i WHERE i.tenant_id = p_tenant_id;
                    GET DIAGNOSTICS row_count = ROW_COUNT;
                    table_name := 'identity.tenant_invitations';
                    RETURN NEXT;

                    DELETE FROM identity.tenant_roles r WHERE r.tenant_id = p_tenant_id;
                    GET DIAGNOSTICS row_count = ROW_COUNT;
                    table_name := 'identity.tenant_roles';
                    RETURN NEXT;

                    DELETE FROM identity."OpenIddictTokens" t WHERE t."Subject" = ANY (doomed::text[]);
                    DELETE FROM identity."OpenIddictAuthorizations" z WHERE z."Subject" = ANY (doomed::text[]);

                    DELETE FROM identity.audit_logs a WHERE a.tenant_id = p_tenant_id;
                    GET DIAGNOSTICS row_count = ROW_COUNT;
                    -- The accounts' own entries. The grant of the platform right stays: the start-up reads it.
                    DELETE FROM identity.audit_logs a
                    WHERE a.tenant_id IS NULL AND (a.user_id = ANY (doomed) OR a.subject_id = ANY (doomed)) AND a.action <> 'PlatformAdminGranted';
                    GET DIAGNOSTICS account_logs = ROW_COUNT;
                    row_count := row_count + account_logs;
                    table_name := 'identity.audit_logs';
                    RETURN NEXT;

                    DELETE FROM identity."AspNetUsers" u WHERE u."Id" = ANY (doomed);
                    GET DIAGNOSTICS row_count = ROW_COUNT;
                    table_name := 'identity.AspNetUsers';
                    RETURN NEXT;

                    DELETE FROM identity.tenants t WHERE t.id = p_tenant_id;
                    GET DIAGNOSTICS row_count = ROW_COUNT;
                    table_name := 'identity.tenants';
                    RETURN NEXT;
                END
                $$;
                """);

            migrationBuilder.Sql("""
                REVOKE ALL ON FUNCTION identity.guard_tenant_deletion() FROM PUBLIC;
                REVOKE ALL ON FUNCTION identity.tenant_deletion_due(text) FROM PUBLIC;
                REVOKE ALL ON FUNCTION identity.delete_due_tenant(text) FROM PUBLIC;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION identity.delete_due_tenant(text);");
            migrationBuilder.Sql("DROP FUNCTION identity.tenant_deletion_due(text);");
            // The trigger goes with its table, the function after it.
            migrationBuilder.Sql("DROP TRIGGER tenant_deletions_guard ON identity.tenant_deletions;");
            migrationBuilder.Sql("DROP FUNCTION identity.guard_tenant_deletion();");
            migrationBuilder.DropTable(
                name: "tenant_deletions",
                schema: "identity");

            migrationBuilder.DropColumn(
                name: "status_before_leaving",
                schema: "identity",
                table: "tenants");
        }
    }
}
