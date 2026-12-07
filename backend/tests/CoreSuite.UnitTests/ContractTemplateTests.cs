using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

/// <summary>The contract template entity: version 1 at creation, consecutive versions, and no version while inactive.</summary>
public class ContractTemplateTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 1, 2, 3, TimeSpan.FromHours(13));

    private static (ContractTemplate Template, ContractTemplateVersion Version) New(string? title = "  Casual agreement ") =>
        ContractTemplate.Create(title, Guid.NewGuid(), "admin@example.com", Now);

    [Fact]
    [Trait("AC", "AC-12.1")]
    public void Create_trims_the_title_and_records_version_1_in_utc()
    {
        var (template, version) = New();

        Assert.Equal(("Casual agreement", 1, true), (template.Title, template.CurrentVersion, template.IsActive));
        Assert.Equal((template.Id, 1, "admin@example.com"), (version.ContractTemplateId, version.Version, version.PublishedBy));
        Assert.Equal(Now.UtcDateTime, version.PublishedAt.UtcDateTime);
        Assert.Equal(TimeSpan.Zero, version.PublishedAt.Offset);
    }

    [Theory]
    [Trait("AC", "AC-12.1")]
    [InlineData(null, "title_required")]
    [InlineData("   ", "title_required")]
    public void Create_refuses_a_blank_title(string? title, string code)
    {
        Assert.Equal(code, Assert.Throws<DomainException>(() => New(title)).Error.Code);
    }

    [Fact]
    [Trait("AC", "AC-12.1")]
    public void Create_accepts_200_characters_and_refuses_201()
    {
        Assert.Equal(200, New(new string('a', 200)).Template.Title.Length);
        Assert.Equal("title_too_long", Assert.Throws<DomainException>(() => New(new string('a', 201))).Error.Code);
    }

    [Fact]
    [Trait("AC", "AC-12.2")]
    public void Each_publish_adds_the_next_number_and_leaves_the_earlier_rows_alone()
    {
        var (template, first) = New();
        var firstDocument = first.DocumentId;

        var second = template.PublishVersion(Guid.NewGuid(), "admin@example.com", Now.AddHours(1));
        var third = template.PublishVersion(Guid.NewGuid(), "admin@example.com", Now.AddHours(2));

        Assert.Equal([2, 3], [second.Version, third.Version]);
        Assert.Equal(3, template.CurrentVersion);
        Assert.Equal((1, firstDocument, Now.UtcDateTime), (first.Version, first.DocumentId, first.PublishedAt.UtcDateTime));
    }

    [Fact]
    [Trait("AC", "AC-12.13")]
    public void An_inactive_template_refuses_a_version_until_it_is_reactivated()
    {
        var (template, _) = New();
        template.Deactivate();

        var exception = Assert.Throws<DomainException>(() => template.PublishVersion(Guid.NewGuid(), "a", Now));
        Assert.Equal((ErrorKind.Conflict, "contract_template_inactive"), (exception.Error.Kind, exception.Error.Code));
        Assert.Equal(1, template.CurrentVersion);

        template.Reactivate();
        Assert.Equal(2, template.PublishVersion(Guid.NewGuid(), "a", Now).Version);
    }

    [Fact]
    [Trait("AC", "AC-12.2")]
    public void A_version_needs_a_document_and_a_publisher_and_cuts_a_long_publisher_to_the_column()
    {
        var (template, _) = New();

        Assert.Throws<ArgumentException>(() => template.PublishVersion(Guid.Empty, "a", Now));
        Assert.Throws<ArgumentException>(() => template.PublishVersion(Guid.NewGuid(), " ", Now));
        Assert.Equal(100, template.PublishVersion(Guid.NewGuid(), new string('x', 150), Now).PublishedBy.Length);
    }
}
