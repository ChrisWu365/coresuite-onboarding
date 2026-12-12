using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.CandidatePortal;
using CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateSummary;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using static CoreSuite.UnitTests.CandidateTransitionTests;
using static CoreSuite.UnitTests.CandidateTransitionKit;

namespace CoreSuite.UnitTests;

public class CandidateLinkLifecycleTests
{
    private static readonly DateTimeOffset AfterExpiry = Now + Candidate.TokenLifetime + TimeSpan.FromMinutes(1);

    [Theory]
    [Trait("AC", "AC-11.2")]
    [Trait("AC", "AC-11.3")]
    [InlineData(CandidateStatus.Invited)]
    [InlineData(CandidateStatus.ContractReady)]
    public void An_expired_link_is_replaced_by_a_new_one_with_a_fresh_seven_day_expiry(CandidateStatus status)
    {
        var candidate = InStatus(status);
        var past = candidate.TokenExpiresAt + TimeSpan.FromMinutes(1);
        var oldHash = candidate.TokenHash;

        var token = candidate.ResendExpiredLink(past);

        Assert.Equal(CandidateToken.Hash(token), candidate.TokenHash);
        Assert.NotEqual(oldHash, candidate.TokenHash);
        Assert.Equal(past + Candidate.TokenLifetime, candidate.TokenExpiresAt);
        Assert.Equal(status, candidate.Status);
    }

    [Fact]
    [Trait("AC", "AC-23.3")]
    public void The_statuses_allowing_a_link_resend_are_pinned()
    {
        // The dashboard's expired-link task filters by this set, derived by probing the machine on a default instance: the probe
        // is only right while ResendLink has no guard on candidate state, so a change to the machine shows up here.
        Assert.Equal(
            [CandidateStatus.Invited, CandidateStatus.ContractReady, CandidateStatus.ContractSigned],
            Candidate.StatusesAllowingLinkResend);
    }

    [Fact]
    [Trait("AC", "AC-11.4")]
    public void A_link_that_still_works_is_never_replaced()
    {
        var candidate = NewCandidate();
        var hash = candidate.TokenHash;
        var expiry = candidate.TokenExpiresAt;

        var exception = Assert.Throws<DomainException>(() => candidate.ResendExpiredLink(expiry - TimeSpan.FromSeconds(1)));

        Assert.Equal("link_still_valid", exception.Error.Code);
        Assert.Equal(ErrorKind.Conflict, exception.Error.Kind);
        Assert.Equal(hash, candidate.TokenHash);
        Assert.Equal(expiry, candidate.TokenExpiresAt);
    }

    [Theory]
    [Trait("AC", "AC-11.6")]
    [Trait("AC", "AC-11.10")]
    [InlineData(CandidateStatus.DetailsSubmitted)]
    [InlineData(CandidateStatus.PendingReview)]
    [InlineData(CandidateStatus.ReadyForActivation)]
    [InlineData(CandidateStatus.Rejected)]
    public void A_candidate_who_cannot_edit_gets_no_new_link_even_when_the_old_one_expired(CandidateStatus status)
    {
        var candidate = InStatus(status);
        var hash = candidate.TokenHash;

        Assert.Throws<DomainException>(() => candidate.ResendExpiredLink(DateTimeOffset.UtcNow.AddDays(30)));

        Assert.Equal(hash, candidate.TokenHash);
        Assert.Equal(status, candidate.Status);
    }

    [Fact]
    [Trait("AC", "AC-11.6")]
    public void A_rejected_candidate_is_closed_before_anything_else_and_a_finished_one_is_locked()
    {
        Assert.Equal(PortalErrors.Closed, PortalAccess.Denial(InStatus(CandidateStatus.Rejected), AfterExpiry.AddDays(30)));
        Assert.Equal(PortalErrors.Closed, PortalAccess.Denial(InStatus(CandidateStatus.Rejected), Now));
        Assert.Equal(PortalErrors.Locked, PortalAccess.Denial(InStatus(CandidateStatus.ReadyForActivation), Now));
        Assert.Equal(PortalErrors.Expired, PortalAccess.Denial(NewCandidate(), AfterExpiry));
        Assert.Null(PortalAccess.Denial(NewCandidate(), Now));
        Assert.Equal(PortalErrors.NotFound, PortalAccess.Denial(null, Now));
        Assert.Equal("closed", PortalErrors.Closed.Code);
    }

    [Theory]
    [Trait("AC", "AC-11.12")]
    [InlineData("049091850", 3, "850")]
    [InlineData("12-3456-7890123-00", 4, "2300")]
    [InlineData("12", 3, "12")]
    [InlineData("", 3, null)]
    [InlineData(null, 3, null)]
    public void Digits_are_masked_down_to_the_last_few(string? stored, int count, string? expected) =>
        Assert.Equal(expected, CandidateSummaryResponse.LastDigits(stored, count));

    [Fact]
    [Trait("AC", "AC-11.12")]
    public void The_summary_holds_only_the_last_digits_and_no_health_details()
    {
        var candidate = NewCandidate();
        candidate.Fill(Now);
        candidate.SaveHealth(
            new HealthDeclarations(new(true, "Secret illness detail"), new(false, null), new(false, null), new(true, null), new(true, null)), Now);
        candidate.Submit(Now, hasRightToWorkDocument: true);

        var summary = CandidateSummaryResponse.From(candidate, []);

        Assert.Equal("850", summary.IrdNumberLast3);
        Assert.Equal("3000", summary.BankAccountLast4);
        Assert.Equal(new HealthSummary(true, false, false, true, true), summary.Health);
        var json = System.Text.Json.JsonSerializer.Serialize(summary);
        Assert.DoesNotContain("49091850", json);
        Assert.DoesNotContain("1234567890123", json);
        Assert.DoesNotContain("12-3456", json);
        Assert.DoesNotContain("Secret illness detail", json);
    }

    [Fact]
    [Trait("AC", "AC-11.14")]
    public void A_candidate_without_wizard_answers_gives_a_summary_with_nulls()
    {
        var summary = CandidateSummaryResponse.From(NewCandidate(), []);

        Assert.Equal("Jane Doe", summary.FullName);
        Assert.Null(summary.IrdNumberLast3);
        Assert.Null(summary.BankAccountLast4);
        Assert.Null(summary.Health);
        Assert.Null(summary.LegalFirstName);
        Assert.Empty(summary.Documents);
    }

    [Fact]
    [Trait("AC", "AC-11.11")]
    public void The_summary_lists_only_documents_the_candidate_uploaded_by_name_and_date()
    {
        var at = Now;
        DocumentResponse Doc(short type, string code, string name) => new(Guid.NewGuid(), type, code, name, 10, at, at);
        var documents = new[]
        {
            Doc(DocumentTypeIds.RightToWork, "RightToWork", "passport.pdf"),
            Doc(DocumentTypeIds.SignedContracts, "SignedContracts", "hr-contract.pdf"),
        };

        var summary = CandidateSummaryResponse.From(NewCandidate(), documents);

        var listed = Assert.Single(summary.Documents);
        Assert.Equal("passport.pdf", listed.OriginalFileName);
        Assert.Equal(at, listed.UploadedAt);
    }
}
