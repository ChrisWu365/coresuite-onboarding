using System.Net;
using CoreSuite.Modules.Identity.Features.Platform;
using CoreSuite.Modules.Identity.Security;
using static CoreSuite.IntegrationTests.PlatformKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The platform administrator sets or clears a company's reply-to address (slice 42, AC-34.20, AC-42.1).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class PlatformReplyToTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-34.20")]
    [Trait("AC", "AC-42.1")]
    public async Task An_address_is_set_then_cleared_and_each_change_is_one_history_row_with_the_new_address()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin);
        Assert.Null(tenant.ReplyTo);

        var set = await ReadAsync<TenantDetail>(await ReplyToAsync(admin, tenant.Id, "people@acme.example", tenant.Version));
        var cleared = await ReadAsync<TenantDetail>(await ReplyToAsync(admin, tenant.Id, null, set.Version));

        Assert.Equal("people@acme.example", set.ReplyTo);
        Assert.NotEqual(tenant.Version, set.Version);
        Assert.Null(cleared.ReplyTo);
        Assert.Null((await GetAsync(admin, tenant.Id)).ReplyTo);
        var rows = (await factory.PlatformHistoryAsync(tenant.Id)).Where(row => row.Action == AuditAction.TenantReplyToChanged).ToList();
        Assert.Equal(["people@acme.example", string.Empty], rows.Select(row => row.Note ?? string.Empty));
        Assert.All(rows, row => Assert.Equal(tenant.Id, row.TenantId));
    }

    [Fact]
    [Trait("AC", "AC-34.20")]
    public async Task An_address_in_any_domain_is_stored_trimmed_and_an_empty_text_clears_it()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin);

        var set = await ReadAsync<TenantDetail>(await ReplyToAsync(admin, tenant.Id, "  boss@some-other-domain.example  ", tenant.Version));
        var cleared = await ReadAsync<TenantDetail>(await ReplyToAsync(admin, tenant.Id, "  ", set.Version));

        Assert.Equal("boss@some-other-domain.example", set.ReplyTo);
        Assert.Null(cleared.ReplyTo);
    }

    [Theory]
    [Trait("AC", "AC-34.20")]
    [InlineData("not-an-address")]
    [InlineData("a@b.example, c@d.example")]
    [InlineData("a@b.example\r\nBcc: x@y.example")]
    [InlineData("a@b.example\nX: y")]
    [InlineData("\"a\r\nb\"@b.example")]
    public async Task An_invalid_address_or_a_list_is_400_under_reply_to_and_changes_nothing(string replyTo)
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin);

        using var response = await ReplyToAsync(admin, tenant.Id, replyTo, tenant.Version);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("replyTo", await MembersKit.ErrorFieldAsync(response));
        Assert.Equal((null, tenant.Version), ((await GetAsync(admin, tenant.Id)).ReplyTo, (await GetAsync(admin, tenant.Id)).Version));
    }

    [Fact]
    [Trait("AC", "AC-34.20")]
    public async Task An_address_longer_than_the_column_is_400_not_a_database_error()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin);

        using var response = await ReplyToAsync(admin, tenant.Id, new string('a', 250) + "@acme.example", tenant.Version);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-34.20")]
    public async Task An_old_version_is_409_tenant_stale_and_an_unknown_company_is_404()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin);
        (await RenameAsync(admin, tenant.Id, NewName(), tenant.Version)).Dispose();

        using var stale = await ReplyToAsync(admin, tenant.Id, "people@acme.example", tenant.Version);
        using var missing = await ReplyToAsync(admin, Guid.NewGuid().ToString(), "people@acme.example", 1);

        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("tenant_stale", await ReasonOfAsync(stale));
        Assert.Null((await GetAsync(admin, tenant.Id)).ReplyTo);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }
}
