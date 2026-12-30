using System.Text.RegularExpressions;

namespace CoreSuite.UnitTests;

/// <summary>
/// The source rules of tenant isolation (Slice 39). A statement on a tenant table that the EF query filter cannot cover
/// (<c>FromSql</c>, <c>SqlQuery</c>, <c>ExecuteSql</c>) must name the tenant itself, in every part that reads or changes
/// rows: writing the column is not enough. The tables are the 18 <c>hr</c> tenant tables and the <c>identity</c> tables of
/// <c>TenantSourceRules.Tables.cs</c>.
/// </summary>
internal static partial class TenantSourceRules
{
    /// <summary>
    /// The short list of places that leave the tenant of the request: (file under <c>src</c>, word). Start-up and the worker run once per
    /// tenant through <c>TenantScope</c>, which is also where the context is set, and the middleware sets it for a request. The portal
    /// token lookup is no bypass: it calls a database function and reads no tenant table.
    /// </summary>
    public static readonly (string File, string Word)[] AllowedBypasses =
    [
        ("Modules/CoreSuite.Modules.Hr/Tenancy/TenantScope.cs", "IMultiTenantContextSetter"),
        ("Modules/CoreSuite.Modules.Hr/DependencyInjection.cs", "TenantScope.RunAsync"),
        // The files of a deleted company, listed and removed in that company's own scope (slice 60).
        ("Modules/CoreSuite.Modules.Hr/DataDeletion/TenantDataEraser.cs", "TenantScope.RunAsync"),
        ("Modules/CoreSuite.Modules.Hr/Outbox/EmailOutboxTurns.cs", "TenantScope.RunAsync"),
        // Slice 51: the view log and the outcome of a download are saved in scopes of their own, of the request's tenant.
        ("Modules/CoreSuite.Modules.Hr/Features/DataExport/ExportStart.cs", "TenantScope.RunAsync"),
        ("Modules/CoreSuite.Modules.Hr/Features/DataExport/DownloadDataExport/DownloadDataExport.cs", "TenantScope.RunAsync"),
        ("CoreSuite.Api/Tenancy/TenantMiddleware.cs", "SetTenantInfo"),
    ];

    private static readonly string[] BypassWords =
    [
        "IgnoreQueryFilters", "TenantScope.RunAsync", "IMultiTenantContextSetter", "SetTenantInfo", "TenantMismatchMode", "TenantNotSetMode",
    ];

    /// <summary>The words of <see cref="AllowedBypasses"/>' kind that <paramref name="source"/> uses.</summary>
    public static IEnumerable<string> Bypasses(string source) => BypassWords.Where(word => source.Contains(word, StringComparison.Ordinal));

    /// <summary>How many raw SQL calls (<c>FromSql*</c>, <c>SqlQuery*</c>, <c>ExecuteSql*</c>) <paramref name="source"/> makes.</summary>
    public static int CountCalls(string source) => CallPattern().Count(source);

    public static string SourceRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CoreSuite.slnx")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory?.FullName ?? throw new InvalidOperationException("CoreSuite.slnx not found."), "src");
    }

    /// <summary>Source files of the application, without migrations (generated, and frozen in time).</summary>
    public static IEnumerable<string> SourceFiles() =>
        Directory.EnumerateFiles(SourceRoot(), "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    /// <summary>
    /// Every way <paramref name="source"/> breaks the rules for raw SQL, as short descriptions. A call the scan cannot read counts as a
    /// violation, so the scan never passes by missing a statement.
    /// </summary>
    public static List<string> Violations(string source)
    {
        var found = new List<string>();
        foreach (Match forbidden in ForbiddenPattern().Matches(source))
        {
            found.Add($"{forbidden.Value} is not allowed: use the interpolated FromSql / SqlQuery / ExecuteSql with the tenant inside the statement");
        }

        var statements = StatementPattern().Matches(source);
        var calls = CallPattern().Count(source);
        if (calls != statements.Count)
        {
            found.Add($"{calls} raw SQL call(s) but {statements.Count} readable as an inline interpolated string: write the statement in the call");
        }

        foreach (Match statement in statements)
        {
            var sql = statement.Groups["raw"].Success ? statement.Groups["raw"].Value
                : statement.Groups["verbatim"].Success ? statement.Groups["verbatim"].Value
                : statement.Groups["one"].Value;
            found.AddRange(StatementViolations(sql));
        }

        return found;
    }

    private static List<string> StatementViolations(string statement)
    {
        var found = new List<string>();
        // The one function that reads across tenants (AC-30.9): it returns a tenant id and nothing else, and is not a table.
        var sql = PortalFunctionPattern().Replace(statement, "(portal link function)(");
        // The deletion of one company (slice 60): a function, not a table. It takes the company id and checks itself that it is due.
        sql = DeletionFunctionPattern().Replace(sql, "(company deletion function)(");
        // Statements about a whole table, which no condition can limit (slice 63).
        sql = WholeTablePattern().Replace(sql, "(clean-up of plain notes)");
        // The SET clause writes values, it does not limit rows: "SET tenant_id = {t}" is no condition.
        var conditionText = SetClausePattern().Replace(sql, "SET ");
        var inserted = InsertPattern().Matches(sql).Select(insert => insert.Groups["table"].Index).ToHashSet();
        var references = TablePattern().Matches(sql).Where(table => !inserted.Contains(table.Groups["table"].Index)).Select(Reference).ToList();
        var (tables, conditions) = CountTablesAndConditions(references, conditionText);
        if (conditions < tables)
        {
            found.Add($"{tables} table reference(s) but {conditions} tenant condition(s): {Shorten(sql)}");
        }

        if (CommaJoinPattern().IsMatch(sql))
        {
            found.Add($"comma join: write JOIN with a tenant condition for each table: {Shorten(sql)}");
        }

        // "tenant_id = {t} OR id = {id}" keeps rows of every tenant.
        if (tables > 0 && OrPattern().IsMatch(WithoutParentheses(conditionText)))
        {
            found.Add($"OR outside parentheses: {Shorten(sql)}");
        }

        // A group that holds the tenant condition and an OR of its own level is the same hole inside parentheses: "(tenant_id = {t} OR id = {id})".
        if (tables > 0 && Groups(conditionText).Any(group => KeyCondition(references).IsMatch(group) && OrPattern().IsMatch(WithoutParentheses(group))))
        {
            found.Add($"a parenthesised group with the tenant condition and an OR: {Shorten(sql)}");
        }

        // The tenant condition is counted per table of the known kinds, so a table written any other way would go uncounted.
        var ctes = CteNamePattern().Matches(sql).Select(cte => cte.Groups["name"].Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var other in SourcePattern().Matches(sql).Select(source => source.Groups["name"].Value)
                     .Where(name => !IsCountedTable(name) && !name.Equals("unnest", StringComparison.OrdinalIgnoreCase) && !ctes.Contains(name)))
        {
            found.Add($"table {other} is not written as hr.<name> or as a tenant table of identity: {Shorten(sql)}");
        }

        var doUpdate = DoUpdatePattern().Match(conditionText);
        if (doUpdate.Success && !ConditionPattern().IsMatch(conditionText[doUpdate.Index..]))
        {
            found.Add($"ON CONFLICT DO UPDATE without a tenant condition in its WHERE: {Shorten(sql)}");
        }

        if (AdvisoryPattern().IsMatch(sql) && !sql.Contains("RequiredTenantId()", StringComparison.Ordinal))
        {
            found.Add($"advisory lock whose key does not name the tenant: {Shorten(sql)}");
        }

        foreach (Match insert in InsertPattern().Matches(sql))
        {
            if (NeedsTenantColumn(insert.Groups["schema"].Value, insert.Groups["table"].Value) && !ColumnPattern().IsMatch(insert.Groups["columns"].Value))
            {
                found.Add($"insert into {insert.Groups["table"].Value} without tenant_id: {Shorten(sql)}");
            }
        }

        return found;
    }

    /// <summary>The content of every balanced parenthesised group, nested ones included in the group around them.</summary>
    private static IEnumerable<string> Groups(string text)
    {
        var open = new Stack<int>();
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '(')
            {
                open.Push(i);
            }
            else if (text[i] == ')' && open.Count > 0)
            {
                var start = open.Pop();
                yield return text[(start + 1)..i];
            }
        }
    }

    /// <summary>The text with every parenthesised group removed, innermost first, so only the top level is left.</summary>
    private static string WithoutParentheses(string text)
    {
        string before;
        do
        {
            before = text;
            text = InnermostParentheses().Replace(text, " ");
        }
        while (text != before);
        return text;
    }

    private static string Shorten(string sql)
    {
        var flat = Regex.Replace(sql, @"\s+", " ").Trim();
        return flat[..Math.Min(90, flat.Length)];
    }

    [GeneratedRegex("""\b(?:FromSql|SqlQuery|ExecuteSql)\w*\s*(?:<[^()]*?>)?\s*\(""")]
    private static partial Regex CallPattern();

    // Between "(" and the string only blanks and comments may stand; the string is an interpolated literal.
    [GeneratedRegex("""(?s)\b(?:FromSql|SqlQuery|ExecuteSql)\w*\s*(?:<[^()]*?>)?\s*\((?:\s|/\*(?:(?!\*/).)*\*/|//[^\r\n]*)*\$(?:\"\"\"(?<raw>.*?)\"\"\"|@"(?<verbatim>(?:[^"]|"")*)"|"(?<one>(?:[^"\\]|\\.)*)")""")]
    private static partial Regex StatementPattern();

    [GeneratedRegex(@"\b(?:FromSql(?:Raw|Interpolated)|SqlQuery(?:Raw|Interpolated)|ExecuteSql(?:Raw|Interpolated))\w*|\bNpgsqlCommand\b|\bGetDbConnection\b")]
    private static partial Regex ForbiddenPattern();

    [GeneratedRegex(@"\bhr\.tenant_of_portal_link\(")]
    private static partial Regex PortalFunctionPattern();

    [GeneratedRegex(@"\b(?:hr|identity)\.delete_due_tenant\(")]
    private static partial Regex DeletionFunctionPattern();

    // Exactly these two statements of the notes' clean-up, each as the whole text: VACUUM of the two tables, and the marker comment.
    // They read and change no row. Anything before or after them leaves the statement to the rules.
    [GeneratedRegex(@"\A\s*(?:VACUUM \(FULL, ANALYZE\) hr\.(?:candidates|audit_logs)|COMMENT ON TABLE hr\.audit_logs IS (?:NULL|'clean-up of plain notes pending'))\s*\z")]
    private static partial Regex WholeTablePattern();

    [GeneratedRegex(@"\bSET\b.*?(?=\bWHERE\b|\bFROM\b|\bRETURNING\b|$)", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex SetClausePattern();

    [GeneratedRegex(@"\bDO\s+UPDATE\b", RegexOptions.IgnoreCase)]
    private static partial Regex DoUpdatePattern();

    [GeneratedRegex(@"\bOR\b", RegexOptions.IgnoreCase)]
    private static partial Regex OrPattern();

    [GeneratedRegex(@"(?:\bWITH(?:\s+RECURSIVE)?|,)\s*(?<name>\w+)\s+AS\s*(?:(?:NOT\s+)?MATERIALIZED\s*)?\(", RegexOptions.IgnoreCase)]
    private static partial Regex CteNamePattern();

    [GeneratedRegex(@"\([^()]*\)")]
    private static partial Regex InnermostParentheses();

    [GeneratedRegex(@"\bpg_(?:try_)?advisory\w*", RegexOptions.IgnoreCase)]
    private static partial Regex AdvisoryPattern();

    [GeneratedRegex(@"\btenant_id\b")]
    private static partial Regex ColumnPattern();
}
