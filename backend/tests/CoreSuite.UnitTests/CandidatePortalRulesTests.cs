using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SaveIdentity;
using CoreSuite.Modules.Hr;

namespace CoreSuite.UnitTests;

/// <summary>The rules behind the public link that need no database: who may edit, link expiry, form validation.</summary>
public class CandidatePortalRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);

    private static Candidate InStatus(CandidateStatus status)
    {
        var candidate = Candidate.Create("Jane Doe", "jane@example.com", "Site Manager", Now).Candidate;
        if (status == CandidateStatus.Draft)
        {
            return candidate;
        }

        candidate.FillAndSubmit(Now);
        if (status == CandidateStatus.Submitted)
        {
            return candidate;
        }

        candidate.StartReview();
        switch (status)
        {
            case CandidateStatus.Approved:
                candidate.Approve();
                break;
            case CandidateStatus.Rejected:
                candidate.Reject("Not suitable.");
                break;
            case CandidateStatus.ChangesRequested:
                candidate.RequestChanges("Phone number is wrong.", DateTimeOffset.UtcNow);
                break;
        }

        return candidate;
    }

    [Theory]
    [InlineData(CandidateStatus.Draft, true)]
    [InlineData(CandidateStatus.ChangesRequested, true)]
    [InlineData(CandidateStatus.Submitted, false)]
    [InlineData(CandidateStatus.PendingReview, false)]
    [InlineData(CandidateStatus.Approved, false)]
    [InlineData(CandidateStatus.Rejected, false)]
    public void Only_a_draft_or_a_candidate_asked_for_changes_may_edit(CandidateStatus status, bool editable)
    {
        var candidate = InStatus(status);

        Assert.Equal(status, candidate.Status);
        Assert.Equal(editable, candidate.IsEditableByCandidate);
    }

    [Fact]
    public void The_link_expires_exactly_at_its_expiry_instant()
    {
        var candidate = InStatus(CandidateStatus.Draft);

        Assert.False(candidate.IsTokenExpired(Now));
        Assert.False(candidate.IsTokenExpired(candidate.TokenExpiresAt.AddTicks(-1)));
        Assert.True(candidate.IsTokenExpired(candidate.TokenExpiresAt));
        Assert.True(candidate.IsTokenExpired(candidate.TokenExpiresAt.AddDays(1)));
    }

    [Theory]
    [InlineData(-1, true)] // yesterday
    [InlineData(0, false)] // today is not in the past
    [InlineData(1, false)]
    public void Date_of_birth_must_be_in_the_past(int daysFromToday, bool valid)
    {
        var dateOfBirth = WorkCalendar.Today(DateTimeOffset.UtcNow).AddDays(daysFromToday);

        var result = new SaveIdentityValidator().Validate(Request(dateOfBirth));

        Assert.Equal(valid, result.IsValid);
        if (!valid)
        {
            Assert.Equal("Date of birth must be in the past.", Assert.Single(result.Errors).ErrorMessage);
        }
    }

    [Theory]
    [InlineData(0, true)] // exactly 120 years ago
    [InlineData(-1, false)] // one day more than 120 years ago
    public void Date_of_birth_is_at_most_120_years_ago(int daysFromLimit, bool valid)
    {
        var dateOfBirth = WorkCalendar.Today(DateTimeOffset.UtcNow).AddYears(-Candidate.MaxAgeYears).AddDays(daysFromLimit);

        var result = new SaveIdentityValidator().Validate(Request(dateOfBirth));

        Assert.Equal(valid, result.IsValid);
        if (!valid)
        {
            Assert.Equal("Date of birth must be within the last 120 years.", Assert.Single(result.Errors).ErrorMessage);
        }
    }

    [Fact]
    public void Fields_at_their_maximum_length_are_valid_and_one_character_more_is_not()
    {
        var atLimit = new SaveIdentityRequest(
            "f", null, "l", CandidateFill.ValidIdentity.DateOfBirth, new string('a', 500), new string('1', 50), new string('n', 200), new string('r', 100), new string('2', 50));
        var overLimit = atLimit with { Address = new string('a', 501) };

        Assert.True(new SaveIdentityValidator().Validate(atLimit).IsValid);
        var failure = Assert.Single(new SaveIdentityValidator().Validate(overLimit).Errors);
        Assert.Equal("address", failure.PropertyName);
        Assert.Equal("Address must be at most 500 characters.", failure.ErrorMessage);
    }

    [Fact]
    public void Replacing_a_documents_content_returns_the_key_of_the_file_to_delete()
    {
        var candidateId = Guid.NewGuid();
        var document = new Document
        {
            DocumentTypeId = DocumentTypeIds.IdDocs,
            CandidateId = candidateId,
            OriginalFileName = "first.pdf",
            ContentType = "application/pdf",
            SizeBytes = 100,
            StorageKey = "2026/12/first",
        };

        var replaced = document.ReplaceContent("second.pdf", "application/pdf", 200, "2026/12/second");

        Assert.Equal("2026/12/first", replaced);
        Assert.Equal("second.pdf", document.OriginalFileName);
        Assert.Equal(200, document.SizeBytes);
        Assert.Equal("2026/12/second", document.StorageKey);
        Assert.Equal(candidateId, document.CandidateId);
        Assert.Equal(DocumentTypeIds.IdDocs, document.DocumentTypeId);
    }

    [Theory]
    [InlineData("", "application/pdf", 1L, "2026/12/key")]
    [InlineData("a.pdf", " ", 1L, "2026/12/key")]
    [InlineData("a.pdf", "application/pdf", -1L, "2026/12/key")]
    [InlineData("a.pdf", "application/pdf", 1L, "")]
    public void A_replacement_with_missing_metadata_is_refused_and_changes_nothing(string fileName, string contentType, long size, string storageKey)
    {
        var document = new Document
        {
            DocumentTypeId = DocumentTypeIds.IdDocs,
            OriginalFileName = "first.pdf",
            ContentType = "application/pdf",
            SizeBytes = 100,
            StorageKey = "2026/12/first",
        };

        Assert.ThrowsAny<ArgumentException>(() => document.ReplaceContent(fileName, contentType, size, storageKey));

        Assert.Equal("first.pdf", document.OriginalFileName);
        Assert.Equal("2026/12/first", document.StorageKey);
        Assert.Equal(100, document.SizeBytes);
    }

    [Fact]
    public void A_candidate_may_upload_only_the_five_candidate_document_types()
    {
        Assert.Equal(
            [DocumentTypeIds.CandidateDocs, DocumentTypeIds.IdDocs, DocumentTypeIds.Qualifications, DocumentTypeIds.Other, DocumentTypeIds.RightToWork],
            DocumentTypeIds.AllowedForCandidates.Order());
    }

    private static SaveIdentityRequest Request(DateOnly dateOfBirth) => new(
        "Jane", null, "Doe", dateOfBirth, CandidateFill.ValidIdentity.Address, CandidateFill.ValidIdentity.Phone, CandidateFill.ValidIdentity.EmergencyContactName,
        CandidateFill.ValidIdentity.EmergencyContactRelationship, CandidateFill.ValidIdentity.EmergencyContactPhone);
}
