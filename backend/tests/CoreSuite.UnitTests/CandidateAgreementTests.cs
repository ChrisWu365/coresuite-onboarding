using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.CandidatePortal;
using CoreSuite.SharedKernel;
using static CoreSuite.UnitTests.CandidateTransitionTests;
using static CoreSuite.UnitTests.CandidateTransitionKit;

namespace CoreSuite.UnitTests;

/// <summary>What the agreement is merged from, when HR must review first, and what the portal shows in each status.</summary>
public class CandidateAgreementTests
{
    [Fact]
    [Trait("AC", "AC-13.8")]
    public void The_merge_values_carry_every_tag_in_the_agreement_format()
    {
        var candidate = InStatus(CandidateStatus.PendingReview);
        var today = new DateOnly(2026, 12, 7);

        var values = candidate.MergeValues(today);

        Assert.Equal("Jane Quinn Doe", values["legal_full_name"]);
        Assert.Equal("Jane Doe", values["preferred_name"]);
        Assert.Equal("1 Queen Street, Auckland", values["residential_address"]);
        Assert.Equal("Site Manager", values["job_role"]);
        Assert.Equal("$25.50", values["hourly_rate"]);
        Assert.Equal("20 December 2026", values["start_date"]);
        Assert.Equal("049-091-850", values["ird_number"]);
        Assert.Equal("7 December 2026", values["agreement_date"]);
        Assert.Equal(8, values.Count);
    }

    [Fact]
    [Trait("AC", "AC-13.8")]
    public void A_candidate_without_a_middle_name_has_a_legal_name_without_a_double_space()
    {
        var candidate = NewCandidate();
        candidate.Fill(Now, CandidateFill.ValidIdentity with { LegalMiddleName = null });

        Assert.Equal("Jane Doe", candidate.MergeValues(new DateOnly(2026, 12, 7))["legal_full_name"]);
    }

    [Fact]
    [Trait("AC", "AC-13.12")]
    public void Merging_needs_a_pay_rate_and_a_start_date()
    {
        var withoutTerms = Candidate.Create("Jane", "jane@example.com", "Cook", Now).Candidate;

        var exception = Assert.Throws<DomainException>(() => withoutTerms.MergeValues(new DateOnly(2026, 12, 7)));

        Assert.Equal("payRate", exception.Error.Field);
    }

    [Theory]
    [Trait("AC", "AC-13.11")]
    [InlineData(false, true, true, false)]
    [InlineData(true, true, true, true)]
    [InlineData(false, false, true, true)]
    [InlineData(false, true, false, true)]
    public void Review_is_needed_when_asked_for_or_when_the_invite_lacked_a_term(bool review, bool hasStart, bool hasRate, bool expected)
    {
        var candidate = Candidate.Create(
            "Jane", "jane@example.com", "Cook", Now, hasRate ? 25m : null, null, hasStart ? new DateOnly(2026, 12, 20) : null, review).Candidate;

        Assert.Equal(expected, candidate.NeedsReview);
    }

    [Fact]
    [Trait("AC", "AC-13.12")]
    public void Approval_changes_the_pay_rate_only_in_review_and_checks_it()
    {
        var candidate = InStatus(CandidateStatus.PendingReview);

        Assert.Equal(25.5m, candidate.ChangePayRate(27m));
        Assert.Equal(27m, candidate.PayRate);
        Assert.Throws<DomainException>(() => candidate.ChangePayRate(0m));
        Assert.Throws<DomainException>(() => InStatus(CandidateStatus.ContractReady).ChangePayRate(30m));
    }

    [Fact]
    [Trait("AC", "AC-13.12")]
    public void A_start_date_is_provided_once_and_not_in_the_past()
    {
        var legacy = Candidate.Create("Jane", "jane@example.com", "Cook", Now, 25m).Candidate;
        legacy.FillAndSubmit(Now);

        Assert.Throws<DomainException>(() => legacy.ProvideStartDate(new DateOnly(2026, 12, 2), Now));
        legacy.ProvideStartDate(new DateOnly(2026, 12, 3), Now);

        Assert.Equal(new DateOnly(2026, 12, 3), legacy.StartDate);
        Assert.Equal("start_date_already_set", Assert.Throws<DomainException>(() => legacy.ProvideStartDate(new DateOnly(2026, 12, 9), Now)).Error.Code);
    }

    [Fact]
    [Trait("AC", "AC-13.12")]
    public void Approval_issues_a_new_link_and_only_the_first_template_lock_is_accepted()
    {
        var candidate = InStatus(CandidateStatus.PendingReview);
        var oldHash = candidate.TokenHash;

        var token = candidate.AgreementGeneratedAfterReview(Now);

        Assert.NotEqual(oldHash, candidate.TokenHash);
        Assert.Equal(CandidateToken.Hash(token), candidate.TokenHash);
        Assert.Throws<InvalidOperationException>(() => candidate.LockTemplateVersion(Guid.NewGuid()));
    }

    [Theory]
    [Trait("AC", "AC-13.16")]
    [Trait("AC", "AC-13.17")]
    [Trait("AC", "AC-13.18")]
    [InlineData(CandidateStatus.Invited, false, null)]
    [InlineData(CandidateStatus.Invited, true, "expired")]
    [InlineData(CandidateStatus.PendingReview, false, "locked")]
    [InlineData(CandidateStatus.PendingReview, true, "locked")]
    [InlineData(CandidateStatus.ContractReady, false, "locked")]
    [InlineData(CandidateStatus.ContractReady, true, "expired")]
    [InlineData(CandidateStatus.ReadyForActivation, false, "locked")]
    [InlineData(CandidateStatus.Active, true, "locked")]
    [InlineData(CandidateStatus.Rejected, true, "closed")]
    [InlineData(CandidateStatus.Rejected, false, "closed")]
    public void The_portal_denial_follows_the_status_then_the_expiry(CandidateStatus status, bool expired, string? reason)
    {
        var candidate = InStatus(status);
        var at = expired ? candidate.TokenExpiresAt.AddMinutes(1) : Now;

        Assert.Equal(reason, PortalAccess.Denial(candidate, at)?.Code);
    }

    [Theory]
    [Trait("AC", "AC-13.17")]
    [InlineData(CandidateStatus.ContractReady, false, null)]
    [InlineData(CandidateStatus.ContractReady, true, "expired")]
    [InlineData(CandidateStatus.Invited, false, "no_agreement")]
    [InlineData(CandidateStatus.PendingReview, false, "no_agreement")]
    [InlineData(CandidateStatus.ReadyForActivation, false, "no_agreement")]
    [InlineData(CandidateStatus.Rejected, false, "closed")]
    public void The_agreement_is_shown_only_in_contract_ready_with_a_working_link(CandidateStatus status, bool expired, string? reason)
    {
        var candidate = InStatus(status);
        var at = expired ? candidate.TokenExpiresAt.AddMinutes(1) : Now;

        Assert.Equal(reason, PortalAccess.AgreementDenial(candidate, at)?.Code);
        Assert.Equal("link_not_found", PortalAccess.AgreementDenial(null, at)!.Code);
    }
}
