using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

/// <summary>What a limit leaves of a role, and who may say that a connection has none (slice 55).</summary>
public class SiteLimitRulesTests
{
    [Fact]
    [Trait("AC", "AC-55.9")]
    public void Of_all_permissions_a_limited_member_keeps_exactly_four()
    {
        var kept = SiteLimitRules.Effective(Enum.GetValues<PermissionKey>(), siteLimited: true);

        Assert.Equal(
            new[] { PermissionKey.EmployeesRead, PermissionKey.SitesRead, PermissionKey.HsRead, PermissionKey.HsManage }.Order(),
            kept.Order());
    }

    [Fact]
    [Trait("AC", "AC-55.21")]
    public void Only_these_files_say_that_a_connection_has_no_limit()
    {
        string[] Saying(string text) =>
        [
            .. TenantSourceRules.SourceFiles()
                .Where(path => File.ReadAllText(path).Contains(text, StringComparison.Ordinal))
                .Select(path => Path.GetFileName(path)!).Order(StringComparer.Ordinal),
        ];

        Assert.Equal(["TenantMiddleware.cs", "TenantScope.cs"], Saying("SiteScope.Everyone"));
        Assert.Equal(["TenantConnectionInterceptor.cs", "TenantSetup.cs"], Saying("app.site_access"));
        Assert.Equal(["TenantConnectionInterceptor.cs"], Saying("AccessSetting"));
    }

    [Fact]
    [Trait("AC", "AC-55.6")]
    public void A_long_list_of_sites_is_cut_at_the_end()
    {
        var names = Enumerable.Range(1, 100).Select(number => $"Site number {number}").ToList();

        var note = SiteHistory.Change(false, [], true, names);

        Assert.True(note.Length <= 500);
        Assert.StartsWith("All sites → Only: Site number 1, ", note, StringComparison.Ordinal);
        Assert.EndsWith(" more", note, StringComparison.Ordinal);
    }
}
