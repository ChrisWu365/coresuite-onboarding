namespace CoreSuite.UnitTests;

/// <summary>AC-29.20 and AC-29.21: tenant conditions in raw SQL, and the short list of places that bypass the query filter.</summary>
public class TenantSourceRulesTests
{
    [Fact]
    [Trait("AC", "AC-29.20")]
    public void Every_raw_statement_in_the_application_names_the_tenant()
    {
        var files = TenantSourceRules.SourceFiles().ToList();
        var calls = files.Sum(file => TenantSourceRules.CountCalls(File.ReadAllText(file)));

        // A scan that finds nothing would pass for the wrong reason; Violations itself fails for a call it cannot read.
        Assert.True(calls >= 30, $"Only {calls} raw statements found.");
        var violations = files.SelectMany(file => TenantSourceRules.Violations(File.ReadAllText(file)).Select(v => $"{Path.GetFileName(file)}: {v}")).ToList();
        Assert.Empty(violations);
    }

    [Theory]
    [Trait("AC", "AC-29.20")]
    [InlineData("""db.Sites.FromSql($"SELECT * FROM hr.sites WHERE id = {id} FOR UPDATE")""")]
    // Writing the column is not enough: the select inside the insert reads another tenant's rows.
    [InlineData("""db.Database.ExecuteSqlAsync($"INSERT INTO hr.audit_logs (id, tenant_id) SELECT id, {t} FROM hr.employees WHERE id = ANY({ids})")""")]
    [InlineData("""db.Database.ExecuteSqlAsync($"UPDATE hr.employees SET full_name = {name} WHERE id = {id}")""")]
    [InlineData("""db.Database.ExecuteSqlAsync($"INSERT INTO hr.sites (id, name) VALUES ({id}, {name})")""")]
    [InlineData("""db.Employees.FromSql($"SELECT e.* FROM hr.employees e JOIN hr.sites s ON s.id = e.id WHERE e.tenant_id = {t}")""")]
    // Forms the scan cannot read, or that do not take the statement inline.
    [InlineData("""db.Sites.FromSqlRaw("SELECT * FROM hr.sites WHERE id = {0}", id)""")]
    [InlineData("""db.Database.ExecuteSqlRawAsync("DELETE FROM hr.sites")""")]
    [InlineData("""db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM hr.sites WHERE tenant_id = {t}")""")]
    [InlineData("""db.Database.SqlQueryRaw<int>("SELECT count(*) FROM hr.sites")""")]
    [InlineData("""FormattableString sql = $"SELECT * FROM hr.sites WHERE id = {id}"; db.Sites.FromSql(sql)""")]
    [InlineData("""var sql = $"SELECT * FROM hr.sites WHERE tenant_id = {t}"; db.Sites.FromSql(sql)""")]
    [InlineData("""db.Database.GetDbConnection().CreateCommand()""")]
    [InlineData("""new NpgsqlCommand("DELETE FROM hr.sites", connection)""")]
    // A comment before the string must not hide the statement from the scan.
    [InlineData("""db.Sites.FromSql(/* by id */ $"SELECT * FROM hr.sites WHERE id = {id}")""")]
    [InlineData("db.Sites.FromSql(\n    // by id\n    $\"SELECT * FROM hr.sites WHERE id = {id}\")")]
    // The value written by SET is not a condition.
    [InlineData("""db.Database.ExecuteSqlAsync($"UPDATE hr.employees SET tenant_id = {t} WHERE id = {id}")""")]
    [InlineData("""db.Database.ExecuteSqlAsync($"UPDATE hr.employees SET full_name = {name}, tenant_id = {t} FROM hr.sites s WHERE hr.employees.tenant_id <> {t}")""")]
    // The upsert's update leg may overwrite a row of another tenant.
    [InlineData("""db.Database.ExecuteSqlAsync($"INSERT INTO hr.hs_links (tenant_id, employee_id) VALUES ({t}, {e}) ON CONFLICT (employee_id) DO UPDATE SET token_hash = EXCLUDED.token_hash")""")]
    [InlineData("""db.Database.ExecuteSqlAsync($"INSERT INTO hr.hs_links (tenant_id, employee_id) VALUES ({t}, {e}) ON CONFLICT (employee_id) DO UPDATE SET tenant_id = {t} WHERE hr.hs_links.id = {e}")""")]
    // A comma join names two tables, and one condition covers only one of them.
    [InlineData("""db.Employees.FromSql($"SELECT e.* FROM hr.sites s, hr.employees e WHERE s.tenant_id = {t} AND s.id = e.id")""")]
    [InlineData("""db.Employees.FromSql($"SELECT e.* FROM hr.sites s, hr.employees e WHERE s.tenant_id = {t} AND e.tenant_id = {t}")""")]
    // Two conditions on one alias leave the other table unlimited.
    [InlineData("""db.Employees.FromSql($"SELECT e.* FROM hr.employees e JOIN hr.sites s ON s.id = e.id WHERE e.tenant_id = {t} AND e.tenant_id = {t}")""")]
    // The condition is one branch of an OR.
    [InlineData("""db.Sites.FromSql($"SELECT * FROM hr.sites WHERE tenant_id = {t} OR id = {id}")""")]
    [InlineData("""db.Sites.FromSql($"SELECT * FROM hr.sites WHERE id = {id} OR tenant_id = {t}")""")]
    // The same hole inside parentheses, also with a group nested inside the group.
    [InlineData("""db.Sites.FromSql($"SELECT * FROM hr.sites WHERE (tenant_id = {t} OR id = {id})")""")]
    [InlineData("""db.Sites.FromSql($"SELECT * FROM hr.sites WHERE id = {id} AND (tenant_id = {t} OR is_active) FOR UPDATE")""")]
    [InlineData("""db.Sites.FromSql($"SELECT * FROM hr.sites WHERE (id = {id} OR (tenant_id = {t}))")""")]
    // A table not written as hr.<name> is not counted, so it needs no tenant condition by the count.
    [InlineData("""db.Sites.FromSql($"SELECT * FROM public.sites WHERE tenant_id = {t}")""")]
    [InlineData("""db.Sites.FromSql($"SELECT * FROM sites WHERE tenant_id = {t}")""")]
    [InlineData("""db.Sites.FromSql($"SELECT * FROM hr.sites s JOIN \"hr\".employees e ON e.id = s.id WHERE s.tenant_id = {t}")""")]
    [InlineData("""db.Database.ExecuteSqlAsync($"DELETE FROM hr.sites WHERE tenant_id = {t} AND id IN (SELECT id FROM other.sites)")""")]
    [InlineData("""db.Database.ExecuteSqlAsync($"UPDATE sites SET name = {name} WHERE tenant_id = {t}")""")]
    [InlineData("""db.Database.ExecuteSqlAsync($"INSERT INTO sites (id, tenant_id) VALUES ({id}, {t})")""")]
    // The advisory lock key must carry the tenant.
    [InlineData("""db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))")""")]
    public void The_scan_fails_a_statement_that_misses_the_tenant(string source) =>
        Assert.NotEmpty(TenantSourceRules.Violations(source));

    [Theory]
    [Trait("AC", "AC-29.20")]
    [InlineData("""db.Sites.FromSql($"SELECT * FROM hr.sites WHERE tenant_id = {t} AND id = {id} FOR UPDATE")""")]
    [InlineData("""db.Database.ExecuteSqlAsync($"INSERT INTO hr.sites (id, tenant_id) VALUES ({id}, {t})")""")]
    [InlineData("""db.Database.ExecuteSqlAsync($"INSERT INTO hr.hs_links (tenant_id, employee_id) VALUES ({t}, {e}) ON CONFLICT (employee_id) DO UPDATE SET employee_id = 1 WHERE hr.hs_links.tenant_id = EXCLUDED.tenant_id")""")]
    [InlineData("""db.Database.SqlQuery<int>($"SELECT count(*) FROM hr.document_types")""")]
    // unnest and a CTE are not tables, and FOR UPDATE / DO UPDATE are not a table either.
    [InlineData("""db.Database.ExecuteSqlAsync($"INSERT INTO hr.audit_logs (id, tenant_id) SELECT row.id, {t} FROM unnest({ids}) AS row(id)")""")]
    [InlineData("""db.Database.ExecuteSqlAsync($"WITH moved AS (UPDATE hr.sites SET name = {name} WHERE tenant_id = {t} RETURNING id) SELECT id FROM moved")""")]
    [InlineData("""db.Sites.FromSql($"SELECT * FROM hr.sites WHERE tenant_id = {t} FOR NO KEY UPDATE SKIP LOCKED")""")]
    // Rows are limited by the tenant, and the OR sits inside parentheses.
    [InlineData("""db.Sites.FromSql($"SELECT * FROM hr.sites WHERE tenant_id = {t} AND (name = {a} OR address = {a})")""")]
    [InlineData("""db.Employees.FromSql($"SELECT e.* FROM hr.employees e JOIN hr.sites s ON s.id = e.site_id WHERE e.tenant_id = {t} AND s.tenant_id = {t}")""")]
    [InlineData("""db.Database.ExecuteSqlAsync($"UPDATE hr.employees SET full_name = {name} WHERE tenant_id = {t} AND id = {id}")""")]
    [InlineData("""db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({db.RequiredTenantId()} || ':' || {email}, 0))")""")]
    [InlineData("db.Sites.FromSql(\n    // by id\n    $\"SELECT * FROM hr.sites WHERE tenant_id = {t} AND id = {id}\")")]
    public void The_scan_accepts_a_statement_that_names_the_tenant(string source) =>
        Assert.Empty(TenantSourceRules.Violations(source));

    [Fact]
    [Trait("AC", "AC-29.21")]
    public void The_query_filter_and_the_tenant_context_are_touched_only_in_the_named_places()
    {
        var root = TenantSourceRules.SourceRoot();
        var users = TenantSourceRules.SourceFiles()
            .Select(file => (Path: Path.GetRelativePath(root, file).Replace('\\', '/'), Text: File.ReadAllText(file)))
            .SelectMany(file => TenantSourceRules.Bypasses(file.Text).Select(word => (file.Path, Word: word)))
            .ToList();

        Assert.NotEmpty(users);
        Assert.All(users, use => Assert.True(
            TenantSourceRules.AllowedBypasses.Any(allowed => allowed.File == use.Path && allowed.Word == use.Word),
            $"{use.Word} in {use.Path} is not one of the named places."));
        // The list holds only places that still use the word.
        Assert.All(TenantSourceRules.AllowedBypasses, allowed => Assert.Contains(users, use => use.Path == allowed.File && use.Word == allowed.Word));
    }

    [Theory]
    [Trait("AC", "AC-29.21")]
    [InlineData("db.Sites.IgnoreQueryFilters()")]
    [InlineData("await TenantScope.RunAsync(scopes, id, work)")]
    [InlineData("scope.ServiceProvider.GetRequiredService<IMultiTenantContextSetter>()")]
    [InlineData("context.SetTenantInfo(info, false)")]
    [InlineData("options.TenantMismatchMode = TenantMismatchMode.Ignore")]
    [InlineData("options.TenantNotSetMode = TenantNotSetMode.Overwrite")]
    public void The_scan_finds_every_way_to_leave_the_tenant(string source) =>
        Assert.NotEmpty(TenantSourceRules.Bypasses(source));
}
