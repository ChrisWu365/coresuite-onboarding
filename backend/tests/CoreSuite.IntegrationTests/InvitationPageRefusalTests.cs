using System.Net;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.AccountKit;
using static CoreSuite.IntegrationTests.MembersKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The invitation page when it must say no (slice 33): gone, closed or throttled links, headers, and what the logs may hold.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class InvitationPageRefusalTests(ApiFactory factory)
{
    private async Task<(MembersTenant Tenant, string Email, string Token, Guid Id)> InvitedAsync(SystemRole role = SystemRole.Member, string? email = null)
    {
        var tenant = await factory.NewTenantAsync();
        email ??= NewEmail();
        var created = await InviteOkAsync(tenant.Client, email, await RoleIdAsync(tenant.Client, role));
        return (tenant, email, TokenOf(MailTo(factory, email)), created.Id);
    }

    [Fact]
    [Trait("AC", "AC-33.11")]
    public async Task An_unknown_token_is_404_and_an_expired_revoked_or_used_one_is_403_without_the_company_name()
    {
        var (tenant, _, token, id) = await InvitedAsync();
        using var browser = factory.CreateBrowser();

        using var unknown = await browser.GetAsync(PageUrl(LinkToken.Generate()));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

        await factory.ExpireAsync(id);
        await AssertGoneAsync(browser, token, "expired", tenant.Name);

        var second = await InviteOkAsync(tenant.Client, NewEmail(), await RoleIdAsync(tenant.Client, SystemRole.Member));
        var revokedToken = TokenOf(MailTo(factory, (await factory.InvitationAsync(second.Id)).Email));
        using var revoke = await PostAsync(tenant.Client, second.Id, "revoke");
        Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);
        await AssertGoneAsync(browser, revokedToken, "withdrawn", tenant.Name);

        var (usedTenant, _, usedToken, usedId) = await InvitedAsync();
        using var joiner = factory.CreateBrowser();
        using var joined = await InvitationPages.CreateAccountAsync(joiner, usedToken);
        Assert.Equal(HttpStatusCode.Redirect, joined.StatusCode);
        await AssertGoneAsync(factory.CreateBrowser(), usedToken, "already been used", usedTenant.Name);
        Assert.Equal(InvitationStatus.Accepted, (await factory.InvitationAsync(usedId)).Status);
    }

    private static async Task AssertGoneAsync(HttpClient browser, string token, string text, string tenantName)
    {
        using var page = await browser.GetAsync(PageUrl(token));
        Assert.Equal(HttpStatusCode.Forbidden, page.StatusCode);
        var html = await page.Content.ReadAsStringAsync();
        Assert.Contains(text, html, StringComparison.Ordinal);
        Assert.DoesNotContain(tenantName, html, StringComparison.Ordinal);
        using var post = await InvitationPagesPost(browser, token);
        Assert.NotEqual(HttpStatusCode.Redirect, post.StatusCode);
    }

    // The form is not on a refused page, so the POST goes without a token of its own: it must be refused all the same.
    private static Task<HttpResponseMessage> InvitationPagesPost(HttpClient browser, string token) =>
        browser.PostAsync(PageUrl(token), new FormUrlEncodedContent(new Dictionary<string, string> { ["NewPassword"] = InvitationPages.Password, ["ConfirmPassword"] = InvitationPages.Password }));

    [Theory]
    [Trait("AC", "AC-33.13")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_suspended_or_expired_company_refuses_acceptance_and_the_invitation_stays_pending(bool suspended)
    {
        var (tenant, email, token, id) = await InvitedAsync();
        if (suspended)
        {
            await factory.SuspendAsync(tenant.Id);
        }
        else
        {
            await factory.ExpireAsync(tenant.Id);
        }

        using var browser = factory.CreateBrowser();
        using var page = await browser.GetAsync(PageUrl(token));
        using var post = await InvitationPagesPost(browser, token);

        Assert.Equal(HttpStatusCode.Forbidden, page.StatusCode);
        Assert.Contains("contact the company", await page.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.NotEqual(HttpStatusCode.Redirect, post.StatusCode);
        Assert.Equal(InvitationStatus.Pending, (await factory.InvitationAsync(id)).Status);
        Assert.False(await factory.InDbAsync(db => db.Users.AnyAsync(row => row.NormalizedEmail == TenantInvitation.Normalize(email))));
    }

    [Fact]
    [Trait("AC", "AC-33.14")]
    public async Task The_page_carries_no_store_and_no_referrer_and_its_post_needs_the_antiforgery_token()
    {
        var (_, _, token, id) = await InvitedAsync();
        using var browser = factory.CreateBrowser();

        using var page = await browser.GetAsync(PageUrl(token));
        using var gone = await browser.GetAsync(PageUrl(LinkToken.Generate()));
        using var noToken = await InvitationPagesPost(browser, token);

        AssertAccountHeaders(page);
        AssertAccountHeaders(gone);
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
        Assert.Equal(InvitationStatus.Pending, (await factory.InvitationAsync(id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-33.14")]
    public async Task Posts_are_limited_per_address_and_per_link_with_a_readable_429_page()
    {
        await using var host = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("RateLimiting:InvitationPostsPerMinute", "5");
            builder.UseSetting("RateLimiting:InvitationPostsPerLinkPerMinute", "3");
        });
        var options = new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true };
        var (_, _, linkToken, _) = await InvitedAsync();
        var (_, _, addressToken, _) = await InvitedAsync();

        // Three posts of one link from one address are allowed; a fourth from another address is refused: the link is limited, not the person.
        using var first = host.CreateClient(options);
        first.UseAddress("10.30.0.1");
        for (var attempt = 0; attempt < 3; attempt++)
        {
            using var allowed = await InvitationPages.CreateAccountAsync(first, linkToken, "short");
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        }

        using var second = host.CreateClient(options);
        second.UseAddress("10.30.0.2");
        using var perLink = await InvitationPages.CreateAccountAsync(second, linkToken, "short");
        Assert.Equal(HttpStatusCode.TooManyRequests, perLink.StatusCode);
        Assert.Contains(TooManyText, await perLink.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        AssertAccountHeaders(perLink);

        // Five posts from one address (to links that are not yet used up) are allowed, the sixth is not.
        using var third = host.CreateClient(options);
        third.UseAddress("10.30.0.3");
        for (var attempt = 0; attempt < 3; attempt++)
        {
            using var allowed = await InvitationPages.CreateAccountAsync(third, addressToken, "short");
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        }

        var (_, _, otherToken, _) = await InvitedAsync();
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var allowed = await InvitationPages.CreateAccountAsync(third, otherToken, "short");
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        }

        using var perAddress = await InvitationPages.CreateAccountAsync(third, otherToken, "short");
        Assert.Equal(HttpStatusCode.TooManyRequests, perAddress.StatusCode);
        // Only attempts count: the page itself still opens.
        using var page = await third.GetAsync(PageUrl(otherToken));
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-18.9")]
    [Trait("AC", "AC-33.14")]
    public async Task No_log_entry_of_the_invitation_journey_holds_the_token_the_address_or_the_password()
    {
        var tenant = await factory.NewTenantAsync();
        var email = NewEmail();
        using var capture = factory.Logs.Start();
        await InviteOkAsync(tenant.Client, email, await RoleIdAsync(tenant.Client, SystemRole.Member));
        var token = TokenOf(MailTo(factory, email));
        using var browser = factory.CreateBrowser();
        using var unknown = await browser.GetAsync(PageUrl(LinkToken.Generate()));
        using var weak = await InvitationPages.CreateAccountAsync(browser, token, "short");
        using var created = await InvitationPages.CreateAccountAsync(browser, token);
        using var failing = await InviteAsync(tenant.Client, $"{RecordingEmailSender.FailingRecipientMarker}-x@coresuite.test", await RoleIdAsync(tenant.Client, SystemRole.Member));

        Assert.Equal(HttpStatusCode.BadGateway, failing.StatusCode);
        var entries = factory.Logs.Entries.ToList();
        Assert.NotEmpty(entries);
        foreach (var entry in entries)
        {
            foreach (var secret in new[] { token, LinkToken.Hash(token), email, InvitationPages.Password, RecordingEmailSender.FailingRecipientMarker })
            {
                Assert.False(entry.AllText.Contains(secret, StringComparison.OrdinalIgnoreCase), $"A secret appears in a {entry.Level} entry of {entry.Category}: {entry.Message}");
            }
        }
    }
}
