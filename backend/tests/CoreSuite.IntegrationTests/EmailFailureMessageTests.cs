using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.Modules.Identity.Tenants;
using static CoreSuite.IntegrationTests.MembersKit;

namespace CoreSuite.IntegrationTests;

/// <summary>What a person reads when an email was not sent: the reason and the way out, never the name of an exception.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmailFailureMessageTests(ApiFactory factory)
{
    private async Task<JsonElement> RefusedInvitationAsync(Exception cause)
    {
        var tenant = await factory.NewTenantAsync();
        var role = await RoleIdAsync(tenant.Client, SystemRole.Member);
        factory.EmailSender.BeforeSend = () => throw cause;
        try
        {
            using var response = await InviteAsync(tenant.Client, NewEmail(), role);
            Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
            return await response.Content.ReadFromJsonAsync<JsonElement>();
        }
        finally
        {
            factory.EmailSender.BeforeSend = null;
        }
    }

    [Fact]
    [Trait("AC", "AC-33.2")]
    public async Task Only_a_service_that_does_not_answer_is_worth_trying_again()
    {
        var unreachable = await RefusedInvitationAsync(new HttpRequestException("connection refused"));
        Assert.Equal("email_unavailable", unreachable.GetProperty("reason").GetString());
        Assert.Equal(
            "The invitation email could not be sent. The email service did not answer. Try again in a few minutes.",
            unreachable.GetProperty("detail").GetString());

        var unexpected = await RefusedInvitationAsync(new InvalidOperationException("secret detail"));
        Assert.Equal("email_failed", unexpected.GetProperty("reason").GetString());
        Assert.DoesNotContain("ry again", unexpected.GetProperty("detail").GetString(), StringComparison.Ordinal);
        Assert.DoesNotContain("secret detail", unexpected.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-05.21")]
    public async Task The_email_log_shows_a_sentence_and_never_an_exception_name_also_for_old_rows()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        await factory.ClearOutboxAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Failed, DateTimeOffset.UtcNow);

        using var raw = await admin.GetAsync(EmailOutboxAdminKit.Url);
        var body = await raw.Content.ReadAsStringAsync();

        Assert.DoesNotContain("Exception", body, StringComparison.Ordinal);
        Assert.Contains("The email could not be sent.", body, StringComparison.Ordinal);
    }
}
