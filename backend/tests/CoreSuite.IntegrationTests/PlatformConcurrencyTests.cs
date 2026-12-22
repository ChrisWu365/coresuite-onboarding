using System.Net;
using static CoreSuite.IntegrationTests.PlatformKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Two administrators changing one company (slice 34, AC-34.13): the version decides, and the row lock keeps the decision whole.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class PlatformConcurrencyTests(ApiFactory factory)
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(1.5);

    private static Task<HttpResponseMessage> Change(HttpClient admin, string kind, string id, uint version) => kind switch
    {
        "name" => RenameAsync(admin, id, NewName(), version),
        "status" => StatusAsync(admin, id, "PastDue", version),
        "replyTo" => ReplyToAsync(admin, id, "people@acme.example", version),
        _ => ExpiryAsync(admin, id, Iso(DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30))), version),
    };

    [Theory]
    [Trait("AC", "AC-34.13")]
    [InlineData("name")]
    [InlineData("status")]
    [InlineData("expiry")]
    [InlineData("replyTo")]
    public async Task A_change_with_an_old_version_is_409_with_the_advice_to_reload_and_changes_nothing(string kind)
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin, status: "Active");
        using var first = await Change(admin, kind, tenant.Id, tenant.Version);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var afterFirst = await GetAsync(admin, tenant.Id);

        using var second = await Change(admin, kind, tenant.Id, tenant.Version);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("version", await MembersKit.ErrorFieldAsync(second));
        Assert.Equal("tenant_stale", await ReasonOfAsync(second));
        var now = await GetAsync(admin, tenant.Id);
        Assert.Equal((afterFirst.Name, afterFirst.Status, afterFirst.ExpiresOn, afterFirst.Version), (now.Name, now.Status, now.ExpiresOn, now.Version));
    }


    [Fact]
    [Trait("AC", "AC-34.13")]
    public async Task Two_changes_with_the_same_version_at_the_same_moment_let_one_win()
    {
        var admin = await factory.PlatformAdminAsync();
        for (var round = 0; round < 4; round++)
        {
            var tenant = await CreateOkAsync(admin, status: "Active");

            var answers = await Task.WhenAll(RenameAsync(admin, tenant.Id, NewName(), tenant.Version), StatusAsync(admin, tenant.Id, "Suspended", tenant.Version, "Unpaid"));

            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], answers.Select(answer => answer.StatusCode).Order());
            Assert.Equal(1, (await factory.PlatformHistoryAsync(tenant.Id)).Count(row => row.Action != CoreSuite.Modules.Identity.Security.AuditAction.TenantCreated));
        }
    }

    // FOR KEY SHARE conflicts with the handler's FOR UPDATE but not with its own plain UPDATE of a non-key column, so without the
    // handler's lock the request would not wait (a FOR NO KEY UPDATE here would also block that UPDATE and prove nothing).
    [Theory]
    [Trait("AC", "AC-34.13")]
    [InlineData("name")]
    [InlineData("status")]
    [InlineData("expiry")]
    [InlineData("replyTo")]
    public async Task A_change_waits_for_a_lock_held_on_the_company_row(string kind)
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin, status: "Active");
        await using var held = await HeldLocks.TakeSqlAsync(factory.OwnerConnectionString, $"SELECT 1 FROM identity.tenants WHERE id = '{tenant.Id}' FOR KEY SHARE");

        var request = Change(admin, kind, tenant.Id, tenant.Version);
        await BlockedRequest.WaitAsync(request, Wait);
        Assert.False(request.IsCompleted, "The request did not wait for the lock on the company row.");
        await held.ReleaseAsync();

        using var response = await request;
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
