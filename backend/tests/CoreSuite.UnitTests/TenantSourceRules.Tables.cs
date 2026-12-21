using System.Text.RegularExpressions;

namespace CoreSuite.UnitTests;

/// <summary>
/// Which tables the scan counts and what limits each of them to one tenant. The 18 <c>hr</c> tenant tables (all but the shared
/// <c>document_types</c>) and the <c>identity</c> tables with a <c>tenant_id</c> column need <c>tenant_id = {…}</c>. <c>identity.tenants</c>
/// is the tenant itself and has no such column: its condition is its own <c>id = {…}</c>. <c>identity</c> has no row-level security
/// (slice 33), so for these tables the condition inside the statement is the only tenant guard. Any other <c>identity</c> table is
/// refused until someone adds it here on purpose.
/// </summary>
internal static partial class TenantSourceRules
{
    private static readonly string[] IdentityTenantTables = ["tenant_members", "tenant_roles", "tenant_invitations"];

    private const string TenantRowTable = "tenants";

    private const string InvitationTable = "tenant_invitations";

    private static (string Schema, string Name) Reference(Match table) => (table.Groups["schema"].Value.ToLowerInvariant(), table.Groups["table"].Value.ToLowerInvariant());

    /// <summary>
    /// The one lookup that has no tenant yet: an invitation found by the hash of its link's token, which is unique across the
    /// installation and is how the tenant is found (as the portal-link function is for <c>hr</c>). It counts as the condition of
    /// the <c>tenant_invitations</c> table it names, and of no other table, so a join with another tenant table still fails.
    /// </summary>
    private static (int Tables, int Conditions) CountTablesAndConditions(List<(string Schema, string Name)> references, string conditionText)
    {
        var tenantTables = references.Count(table => NeedsTenantColumn(table.Schema, table.Name));
        var tenantRows = references.Count(table => table is ("identity", TenantRowTable));
        var invitations = references.Count(table => table is ("identity", InvitationTable));
        // One alias counts once: "e.tenant_id = {t} AND e.tenant_id = {t}" leaves the other table of a join unlimited.
        var conditions = Math.Min(tenantTables, DistinctConditions(ConditionPattern(), conditionText))
            + Math.Min(invitations, DistinctConditions(TokenHashConditionPattern(), conditionText))
            + (tenantRows > 0 ? Math.Min(tenantRows, DistinctConditions(IdConditionPattern(), conditionText)) : 0);
        return (tenantTables + tenantRows, conditions);
    }

    private static int DistinctConditions(Regex pattern, string text)
    {
        var aliases = pattern.Matches(text).Select(condition => condition.Groups["alias"].Value).ToList();
        return aliases.Count(alias => alias.Length == 0) + aliases.Where(alias => alias.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Count();
    }

    /// <summary>The conditions that limit rows, for the "condition and an OR in one group" check.</summary>
    private static Regex KeyCondition(List<(string Schema, string Name)> references) =>
        references.Any(table => table is ("identity", TenantRowTable)) ? TenantRowKeyPattern() : TenantKeyPattern();

    private static bool NeedsTenantColumn(string schema, string table) => schema.ToLowerInvariant() switch
    {
        "hr" => !table.Equals("document_types", StringComparison.OrdinalIgnoreCase),
        "identity" => IdentityTenantTables.Contains(table.ToLowerInvariant()),
        _ => false,
    };

    /// <summary>True for a table the scan knows how to limit: written as <c>hr.&lt;name&gt;</c> or <c>identity.&lt;name&gt;</c> of the lists above.</summary>
    private static bool IsCountedTable(string name)
    {
        var parts = name.Split('.');
        return parts.Length == 2 && (parts[0].Equals("hr", StringComparison.OrdinalIgnoreCase)
            || (parts[0].Equals("identity", StringComparison.OrdinalIgnoreCase)
                && (parts[1].Equals(TenantRowTable, StringComparison.OrdinalIgnoreCase) || IdentityTenantTables.Contains(parts[1].ToLowerInvariant()))));
    }

    // Every table named, qualified columns like hr.hs_links.tenant_id excluded.
    [GeneratedRegex(@"\b(?<schema>hr|identity)\.(?<table>\w+)\b(?!\.)", RegexOptions.IgnoreCase)]
    private static partial Regex TablePattern();

    [GeneratedRegex(@"\b(?:hr|identity)\.\w+\b(?:\s+(?:AS\s+)?\w+)?\s*,\s*(?:hr|identity)\.\w+", RegexOptions.IgnoreCase)]
    private static partial Regex CommaJoinPattern();

    // What a statement reads from or writes to; "FOR UPDATE", "FOR NO KEY UPDATE" and "DO UPDATE SET" are not a table. A subquery ("FROM (") has no name.
    [GeneratedRegex(@"\b(?:FROM|JOIN|INTO|(?<!\bFOR\s)(?<!\bKEY\s)(?<!\bDO\s)UPDATE)\s+(?<name>[^\s(),;]+)", RegexOptions.IgnoreCase)]
    private static partial Regex SourcePattern();

    [GeneratedRegex(@"(?:\b(?<alias>\w+)\.)?\btenant_id\s*=\s*(?:\{|EXCLUDED\.tenant_id)")]
    private static partial Regex ConditionPattern();

    [GeneratedRegex(@"(?:\b(?<alias>\w+)\.)?\btoken_hash\s*=\s*\{")]
    private static partial Regex TokenHashConditionPattern();

    [GeneratedRegex(@"(?:\b(?<alias>\w+)\.)?\bid\s*=\s*\{")]
    private static partial Regex IdConditionPattern();

    [GeneratedRegex(@"(?:\b(?<alias>\w+)\.)?\b(?:tenant_id|token_hash)\s*=\s*(?:\{|EXCLUDED\.tenant_id)")]
    private static partial Regex TenantKeyPattern();

    [GeneratedRegex(@"(?:\b(?<alias>\w+)\.)?\b(?:tenant_id|token_hash|id)\s*=\s*(?:\{|EXCLUDED\.tenant_id)")]
    private static partial Regex TenantRowKeyPattern();

    [GeneratedRegex(@"INSERT\s+INTO\s+(?<schema>hr|identity)\.(?<table>\w+)\s*\((?<columns>[^)]*)\)", RegexOptions.IgnoreCase)]
    private static partial Regex InsertPattern();
}
