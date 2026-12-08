using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using static CoreSuite.UnitTests.CandidateFill;
using static CoreSuite.UnitTests.CandidateTransitionTests;
using static CoreSuite.UnitTests.CandidateTransitionKit;

namespace CoreSuite.UnitTests;

public class CandidateTests
{
    [Fact]
    public void A_new_candidate_is_invited_with_trimmed_fields_and_a_seven_day_link()
    {
        var (candidate, _) = Candidate.Create("  Jane Doe  ", "  jane@example.com ", "  Site Manager ", Now);

        Assert.NotEqual(Guid.Empty, candidate.Id);
        Assert.Equal("Jane Doe", candidate.FullName);
        Assert.Equal("jane@example.com", candidate.Email);
        Assert.Equal("Site Manager", candidate.PositionTitle);
        Assert.Equal(CandidateStatus.Invited, candidate.Status);
        Assert.Equal(Now.AddDays(7), candidate.TokenExpiresAt);
        Assert.Null(candidate.SubmittedAt);
        Assert.Null(candidate.DateOfBirth);
        Assert.Null(candidate.ReviewNote);
        Assert.Null(candidate.ConvertedEmployeeId);
    }

    [Fact]
    public void The_link_expiry_is_stored_in_utc()
    {
        var local = new DateTimeOffset(2026, 12, 3, 22, 0, 0, TimeSpan.FromHours(13));

        var (candidate, _) = Candidate.Create("Jane Doe", "jane@example.com", "Site Manager", local);

        Assert.Equal(TimeSpan.Zero, candidate.TokenExpiresAt.Offset);
        Assert.Equal(local.AddDays(7), candidate.TokenExpiresAt);
    }

    [Theory]
    [InlineData("", "jane@example.com", "Site Manager", "fullName")]
    [InlineData("   ", "jane@example.com", "Site Manager", "fullName")]
    [InlineData("Jane Doe", "", "Site Manager", "email")]
    [InlineData("Jane Doe", "jane@example.com", " ", "positionTitle")]
    public void A_blank_required_field_is_rejected(string fullName, string email, string positionTitle, string paramName)
    {
        var exception = Assert.Throws<ArgumentException>(() => Candidate.Create(fullName, email, positionTitle, Now));

        Assert.Equal(paramName, exception.ParamName);
    }

    [Fact]
    public void Over_long_fields_are_rejected_and_the_maximum_is_accepted()
    {
        var name = new string('n', Candidate.NameMaxLength);
        var email = new string('e', Candidate.EmailMaxLength);
        var title = new string('t', Candidate.PositionTitleMaxLength);

        var (candidate, _) = Candidate.Create(name, email, title, Now);

        Assert.Equal(name, candidate.FullName);
        Assert.Equal("fullName", Assert.Throws<ArgumentException>(() => Candidate.Create(name + "n", email, title, Now)).ParamName);
        Assert.Equal("email", Assert.Throws<ArgumentException>(() => Candidate.Create(name, email + "e", title, Now)).ParamName);
        Assert.Equal("positionTitle", Assert.Throws<ArgumentException>(() => Candidate.Create(name, email, title + "t", Now)).ParamName);
    }

    [Fact]
    public void Submit_stores_the_trimmed_details_and_the_submission_time()
    {
        var candidate = NewCandidate();
        var at = Now.AddDays(2);

        candidate.FillAndSubmit(at, ValidIdentity with { Phone = "  021 555 0100  ", Address = " 1 Queen Street, Auckland " });

        Assert.Equal(CandidateStatus.DetailsSubmitted, candidate.Status);
        Assert.Equal(new DateOnly(1990, 5, 17), candidate.DateOfBirth);
        Assert.Equal("021 555 0100", candidate.Phone);
        Assert.Equal("1 Queen Street, Auckland", candidate.Address);
        Assert.Equal("Alex Doe", candidate.EmergencyContactName);
        Assert.Equal("021 555 0199", candidate.EmergencyContactPhone);
        Assert.Equal("Partner", candidate.EmergencyContactRelationship);
        Assert.Equal(at, candidate.SubmittedAt);
    }

    public static TheoryData<IdentityDetails, string> IncompleteIdentities() => new()
    {
        { ValidIdentity with { DateOfBirth = null }, "Date of birth is required." },
        { ValidIdentity with { Phone = null }, "Mobile phone is required." },
        { ValidIdentity with { Phone = "   " }, "Mobile phone is required." },
        { ValidIdentity with { Address = "" }, "Address is required." },
        { ValidIdentity with { EmergencyContactName = null }, "Emergency contact name is required." },
        { ValidIdentity with { EmergencyContactPhone = " " }, "Emergency contact phone is required." },
        { ValidIdentity with { EmergencyContactRelationship = null }, "Emergency contact relationship is required." },
        { ValidIdentity with { Phone = new string('1', 51) }, "Mobile phone must be at most 50 characters." },
        { ValidIdentity with { Address = new string('a', 501) }, "Address must be at most 500 characters." },
        { ValidIdentity with { EmergencyContactName = new string('n', 201) }, "Emergency contact name must be at most 200 characters." },
        { ValidIdentity with { EmergencyContactPhone = new string('1', 51) }, "Emergency contact phone must be at most 50 characters." },
        { ValidIdentity with { EmergencyContactRelationship = new string('r', 101) }, "Emergency contact relationship must be at most 100 characters." },
    };

    [Theory]
    [MemberData(nameof(IncompleteIdentities))]
    public void Saving_an_identity_with_a_missing_or_over_long_field_is_refused_and_changes_nothing(IdentityDetails identity, string message)
    {
        var candidate = NewCandidate();

        var exception = Assert.Throws<DomainException>(() => candidate.SaveIdentity(identity, Now));

        Assert.Equal(message, exception.Message);
        Assert.Equal(CandidateStatus.Invited, candidate.Status);
        Assert.Null(candidate.SubmittedAt);
        Assert.Null(candidate.DateOfBirth);
        Assert.Null(candidate.Phone);
        Assert.Null(candidate.Address);
        Assert.Null(candidate.EmergencyContactName);
    }

    [Fact]
    public void Submit_accepts_fields_at_their_maximum_length()
    {
        var candidate = NewCandidate();

        candidate.FillAndSubmit(
            Now,
            new IdentityDetails(
                new string('f', 100), new string('m', 100), new string('l', 100), new DateOnly(2000, 1, 1), new string('a', 500),
                new string('1', 50), new string('n', 200), new string('r', 100), new string('2', 50)));

        Assert.Equal(CandidateStatus.DetailsSubmitted, candidate.Status);
    }

    [Fact]
    public void Submit_is_allowed_until_the_link_expires_and_refused_from_that_instant()
    {
        var justInTime = NewCandidate();
        var atExpiry = NewCandidate();
        var late = NewCandidate();
        justInTime.Fill(Now);
        atExpiry.Fill(Now);
        late.Fill(Now);

        justInTime.Submit(Now.AddDays(7).AddTicks(-1), hasRightToWorkDocument: true);
        var first = Assert.Throws<DomainException>(() => atExpiry.Submit(Now.AddDays(7), hasRightToWorkDocument: true));
        var second = Assert.Throws<DomainException>(() => late.Submit(Now.AddDays(30), hasRightToWorkDocument: true));

        Assert.Equal(CandidateStatus.DetailsSubmitted, justInTime.Status);
        Assert.Equal("The submission link has expired.", first.Message);
        Assert.Equal("The submission link has expired.", second.Message);
        Assert.Equal(CandidateStatus.Invited, atExpiry.Status);
        Assert.Null(late.SubmittedAt);
    }

    [Fact]
    public void An_expired_link_refuses_saving_the_details_and_changes_nothing()
    {
        var late = NewCandidate();

        var exception = Assert.Throws<DomainException>(() => late.SaveIdentity(ValidIdentity, Now.AddDays(30)));

        Assert.Equal("The submission link has expired.", exception.Message);
        Assert.Null(late.Phone);
    }

    [Fact]
    public void A_regenerated_link_lets_an_expired_candidate_submit_again()
    {
        var candidate = NewCandidate();
        var later = Now.AddDays(30);
        Assert.Throws<DomainException>(() => candidate.FillAndSubmit(later));

        candidate.RegenerateToken(later);
        candidate.FillAndSubmit(later.AddMinutes(5));

        Assert.Equal(CandidateStatus.DetailsSubmitted, candidate.Status);
    }

    [Fact]
    public void Resubmitting_after_requested_changes_clears_the_review_note()
    {
        var candidate = InStatus(CandidateStatus.PendingReview);
        candidate.RequestChanges("Phone number is wrong.", DateTimeOffset.UtcNow);
        Assert.Equal("Phone number is wrong.", candidate.ReviewNote);

        candidate.Submit(Now, hasRightToWorkDocument: true);

        Assert.Null(candidate.ReviewNote);
    }

    [Fact]
    public void A_null_identity_is_a_programming_error()
    {
        Assert.Throws<ArgumentNullException>(() => NewCandidate().SaveIdentity(null!, Now));
    }
}
