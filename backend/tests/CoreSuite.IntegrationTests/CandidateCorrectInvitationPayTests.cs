using System.Net;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Candidates;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.CorrectionKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>A new email address leads to the agreement, which states the pay rate, so changing it needs <c>pay.read</c>.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidateCorrectInvitationPayTests(ApiFactory factory)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("AC", "AC-46.35")]
    public async Task Changing_the_email_without_pay_read_is_refused_and_changes_nothing(bool rateSet)
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        var id = created.Candidate.Id;
        await ChangeAsync(factory, id, candidate =>
            typeof(Candidate).GetProperty(nameof(Candidate.PayRate))!.SetValue(candidate, rateSet ? 30m : null));
        var newEmail = UniqueEmail("no-pay");

        using var refused = await admin.SendWithoutAsync(
            HttpMethod.Put, $"{CandidatesUrl}/{id}/invitation", Access.NoPay.Without,
            Correction(created.Candidate, ("email", newEmail), ("positionTitle", "Chef")));

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal("permission_denied", await ForbiddenReasonAsync(refused));
        var after = await factory.CandidateAsync(id);
        Assert.Equal(created.Candidate.Email, after.Email);
        Assert.Equal(created.Candidate.PositionTitle, after.PositionTitle);
        Assert.Empty(factory.EmailedTokens(newEmail));
        Assert.DoesNotContain(CandidateAuditActions.InvitationCorrected, await factory.AuditActionsAsync(id));
    }

    [Fact]
    [Trait("AC", "AC-46.35")]
    public async Task A_change_of_case_only_stays_allowed_without_pay_read()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var created = await CreateAsync(admin);
        var upper = created.Candidate.Email.ToUpperInvariant();

        using var response = await admin.SendWithoutAsync(
            HttpMethod.Put, $"{CandidatesUrl}/{created.Candidate.Id}/invitation", Access.NoPay.Without,
            Correction(created.Candidate, ("email", upper)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(upper, (await factory.CandidateAsync(created.Candidate.Id)).Email);
    }
}
