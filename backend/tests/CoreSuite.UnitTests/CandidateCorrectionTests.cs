using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

/// <summary>The correction of an invitation (slice 46).</summary>
public class CandidateCorrectionTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);

    private static InvitationCorrection Same(Candidate candidate) =>
        new(candidate.FullName, candidate.Email, candidate.PositionTitle, null, null);

    [Fact]
    [Trait("AC", "AC-46.20")]
    public void The_changed_fields_are_named_and_an_unchanged_correction_names_none()
    {
        var candidate = CandidateTransitionTests.NewCandidate();
        var start = candidate.StartDate;

        Assert.Empty(candidate.CorrectInvitation(Same(candidate) with { StartDate = start, PayRate = candidate.PayRate }, Today));
        var changed = candidate.CorrectInvitation(
            new InvitationCorrection(" Ann ", "ann@example.com", "Chef", 40m, Today), Today);

        Assert.Equal(["fullName", "email", "positionTitle", "payRate", "startDate"], changed);
        Assert.Equal("Ann", candidate.FullName);
        Assert.Equal(40m, candidate.PayRate);
        Assert.Equal(Today, candidate.StartDate);
    }

    [Fact]
    [Trait("AC", "AC-46.15")]
    public void A_start_date_is_checked_against_today_only_when_it_changes()
    {
        var candidate = CandidateTransitionTests.NewCandidate();
        var later = candidate.StartDate!.Value.AddDays(30);

        Assert.Equal(["positionTitle"], candidate.CorrectInvitation(Same(candidate) with { PositionTitle = "Chef", StartDate = candidate.StartDate }, later));
        var exception = Assert.Throws<DomainException>(
            () => candidate.CorrectInvitation(Same(candidate) with { PositionTitle = "Baker", StartDate = later.AddDays(-1) }, later));

        Assert.Equal("startDate", exception.Error.Field);
        Assert.Equal("Chef", candidate.PositionTitle);
    }

    [Fact]
    [Trait("AC", "AC-46.23")]
    public void The_email_of_a_request_for_changes_must_keep_the_reason_and_the_link()
    {
        var definition = EmailTemplateCatalog.Of(EmailTemplateKey.ChangesRequested);

        Assert.Equal("Please update your details", definition.Subject);
        Assert.Equal(["Reason", "Link"], definition.Required);
    }
}
