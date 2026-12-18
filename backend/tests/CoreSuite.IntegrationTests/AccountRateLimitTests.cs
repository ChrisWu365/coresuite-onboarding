using System.Net;
using static CoreSuite.IntegrationTests.AccountKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Rate limits of sign-in and reset requests (slice 32). One host with small limits; each part uses its own client address.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class AccountRateLimitTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-32.10")]
    [Trait("AC", "AC-32.11")]
    public async Task Sign_in_posts_and_reset_requests_over_the_limit_get_a_readable_429_page()
    {
        await using var host = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("RateLimiting:SignInsPerMinute", "3");
            builder.UseSetting("RateLimiting:ResetRequestsPerHour", "3");
        });
        var options = new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true };

        using var signer = host.CreateClient(options);
        signer.UseAddress("10.20.0.1");
        for (var attempt = 0; attempt < 3; attempt++)
        {
            using var allowed = await OAuthFlow.PostLoginAsync(signer, LoginUrl, ApiFactory.AdminEmail, "Wrong-Password1!");
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        }

        using var refused = await PostFormAsync(signer, "/account/login", "/account/login", new() { ["Email"] = ApiFactory.AdminEmail, ["Password"] = "x" });
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal("text/html", refused.Content.Headers.ContentType?.MediaType);
        Assert.Contains(TooManyText, await refused.Content.ReadAsStringAsync());
        AssertAccountHeaders(refused);
        // Only attempts count: the page itself still opens, and another address is untouched.
        using var page = await signer.GetAsync("/account/login");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        using var neighbour = host.CreateClient(options);
        neighbour.UseAddress("10.20.0.2");
        using var other = await OAuthFlow.PostLoginAsync(neighbour, LoginUrl, ApiFactory.AdminEmail, "Wrong-Password1!");
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);

        using var asker = host.CreateClient(options);
        asker.UseAddress("10.20.0.3");
        for (var request = 0; request < 3; request++)
        {
            using var allowed = await PostForgotAsync(asker, $"someone-{request}@coresuite.test");
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        }

        using var tooMany = await PostForgotAsync(asker, "someone-else@coresuite.test");
        Assert.Equal(HttpStatusCode.TooManyRequests, tooMany.StatusCode);
        Assert.Contains(TooManyText, await tooMany.Content.ReadAsStringAsync());
    }

    [Fact]
    [Trait("AC", "AC-32.11")]
    public async Task More_than_three_requests_for_one_address_send_no_further_email_and_show_the_same_page()
    {
        var (email, _) = await CreateUserAsync(factory);
        using var browser = factory.CreateBrowser();
        string? firstPage = null;

        // The address is compared in normalized form: an upper-case spelling is the same address.
        foreach (var spelling in new[] { email, email.ToUpperInvariant(), email, email.ToUpperInvariant() })
        {
            using var response = await PostForgotAsync(browser, spelling);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var page = Normalized(await response.Content.ReadAsStringAsync());
            Assert.Equal(firstPage ??= page, page);
        }

        Assert.Equal(3, (await WaitForEmailsAsync(factory, email, "PasswordReset", 4)).Count);
        await DrainEmailQueueAsync(factory);
        Assert.Equal(3, factory.EmailSender.Sent.Count(mail => mail.To == email && mail.Kind == "PasswordReset"));
    }
}
