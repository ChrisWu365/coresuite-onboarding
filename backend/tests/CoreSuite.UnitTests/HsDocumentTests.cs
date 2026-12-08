using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

public class HsDocumentTests
{
    private static readonly DateTimeOffset Now = new(2027, 6, 15, 12, 30, 0, TimeSpan.Zero);

    private static readonly HsQuiz Quiz = HsQuiz.Create(
        Enumerable.Range(1, 3).Select(number => new HsQuizQuestion($"Question {number}?", ["Yes", "No"], 0)).ToList()).Value;

    private static HsDocument NewDocument(string? title = "Fire safety", string? description = null) =>
        HsDocument.Create(title, description, true, Guid.NewGuid(), Quiz, HsSourceFormat.Pdf, Now).Document;

    [Fact]
    [Trait("AC", "AC-05.1")]
    public void Create_makes_an_active_version_1_with_a_trimmed_title_and_its_version_row()
    {
        var documentId = Guid.NewGuid();

        var (document, version) = HsDocument.Create("  Fire safety  ", "  Evacuation  ", true, documentId, Quiz, HsSourceFormat.Pdf, Now);

        Assert.NotEqual(Guid.Empty, document.Id);
        Assert.Equal("Fire safety", document.Title);
        Assert.Equal("Evacuation", document.Description);
        Assert.True(document.IsMandatory);
        Assert.True(document.IsActive);
        Assert.Equal(1, document.CurrentVersion);
        Assert.Equal(documentId, document.CurrentDocumentId);
        Assert.Equal(document.Id, version.HsDocumentId);
        Assert.Equal(1, version.Version);
        Assert.Equal(documentId, version.DocumentId);
        Assert.Equal(Now, version.PublishedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [Trait("AC", "AC-05.1")]
    public void A_blank_description_is_stored_as_none(string? description) =>
        Assert.Null(NewDocument(description: description).Description);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [Trait("AC", "AC-05.3")]
    public void Create_refuses_a_blank_title(string? title)
    {
        var exception = Assert.Throws<DomainException>(() => NewDocument(title));

        Assert.Equal(HsDocument.TitleRequired, exception.Error);
    }

    [Fact]
    [Trait("AC", "AC-05.3")]
    public void Title_accepts_200_characters_and_refuses_201()
    {
        Assert.Equal(200, NewDocument(new string('a', 200)).Title.Length);

        Assert.Equal(HsDocument.TitleTooLong, Assert.Throws<DomainException>(() => NewDocument(new string('a', 201))).Error);
    }

    [Fact]
    [Trait("AC", "AC-05.1")]
    public void Description_accepts_2000_characters_and_refuses_2001()
    {
        Assert.Equal(2000, NewDocument(description: new string('a', 2000)).Description!.Length);

        var exception = Assert.Throws<DomainException>(() => NewDocument(description: new string('a', 2001)));

        Assert.Equal(HsDocument.DescriptionTooLong, exception.Error);
    }

    [Fact]
    [Trait("AC", "AC-05.2")]
    public void PublishVersion_increments_the_version_and_points_at_the_new_pdf()
    {
        var document = NewDocument();
        var second = Guid.NewGuid();
        var third = Guid.NewGuid();

        var v2 = document.PublishVersion(second, Quiz, HsSourceFormat.Pdf, Now.AddDays(1));
        var v3 = document.PublishVersion(third, Quiz, HsSourceFormat.Pdf, Now.AddDays(2));

        Assert.Equal((2, second), (v2.Version, v2.DocumentId));
        Assert.Equal((3, third), (v3.Version, v3.DocumentId));
        Assert.Equal(3, document.CurrentVersion);
        Assert.Equal(third, document.CurrentDocumentId);
        Assert.Equal(document.Id, v3.HsDocumentId);
        Assert.Equal(Now.AddDays(2), v3.PublishedAt);
    }

    [Fact]
    [Trait("AC", "AC-05.19")]
    public void An_inactive_document_refuses_a_new_version_and_keeps_its_version()
    {
        var document = NewDocument();
        var current = document.CurrentDocumentId;
        document.Deactivate();

        var exception = Assert.Throws<DomainException>(() => document.PublishVersion(Guid.NewGuid(), Quiz, HsSourceFormat.Pdf, Now));
        var check = Assert.Throws<DomainException>(() => document.EnsureCanPublish(Quiz));

        Assert.Equal(HsDocument.Inactive, exception.Error);
        Assert.Equal(HsDocument.Inactive, check.Error);
        Assert.Equal(1, document.CurrentVersion);
        Assert.Equal(current, document.CurrentDocumentId);
    }

    [Fact]
    [Trait("AC", "AC-05.19")]
    public void Reactivating_allows_a_new_version_again()
    {
        var document = NewDocument();
        document.Deactivate();
        Assert.False(document.IsActive);

        document.Reactivate();

        Assert.True(document.IsActive);
        Assert.Equal(2, document.PublishVersion(Guid.NewGuid(), Quiz, HsSourceFormat.Pdf, Now).Version);
    }

    [Fact]
    [Trait("AC", "AC-05.2")]
    public void PublishVersion_and_Create_refuse_an_empty_document_id()
    {
        var document = NewDocument();

        Assert.Throws<ArgumentException>(() => document.PublishVersion(Guid.Empty, Quiz, HsSourceFormat.Pdf, Now));
        Assert.Throws<ArgumentException>(() => HsDocument.Create("Title", null, false, Guid.Empty, null, HsSourceFormat.Pdf, Now));
        Assert.Equal(1, document.CurrentVersion);
    }
}
