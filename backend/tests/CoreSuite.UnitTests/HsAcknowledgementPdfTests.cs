using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SignInduction;
using CoreSuite.TestSupport;

namespace CoreSuite.UnitTests;

/// <summary>The acknowledgement PDF's content (AC-16.7, AC-16.9).</summary>
public class HsAcknowledgementPdfTests
{
    private static readonly DateTimeOffset Signed = new(2026, 12, 8, 1, 5, 0, TimeSpan.Zero);

    private static AcknowledgementDetails Details(IReadOnlyList<AcknowledgedVersion> versions, SignatureMethod method = SignatureMethod.Typed) => new(
        "Jane Mary Doe", "jane@example.com", versions, Signed, "203.0.113.9", "TestAgent/1.0", method,
        method == SignatureMethod.Typed ? "Jane Mary Doe" : null, method == SignatureMethod.Drawn ? PngKit.Png(120, 50, stroke: true) : null);

    private static string AllText(byte[] pdf)
    {
        using var document = PdfText.Open(pdf);
        return string.Join(' ', document.Pages.Cast<PdfSharp.Pdf.PdfPage>().Select(PdfText.Text));
    }

    [Fact]
    [Trait("AC", "AC-16.7")]
    public void It_states_the_candidate_each_version_with_its_hash_and_outcome_the_declaration_and_the_signing()
    {
        var hash = new string('a', 64);
        var versions = new[]
        {
            new AcknowledgedVersion("Fire safety", 2, hash, HsCompletion.QuizPassed, Signed.AddMinutes(-3), 3),
            new AcknowledgedVersion("Hygiene", 1, new string('b', 64), HsCompletion.ReadConfirmed, Signed.AddMinutes(-2), 0),
        };

        var text = AllText(HsAcknowledgementPdf.Build(Details(versions)));

        Assert.Contains("Jane Mary Doe", text, StringComparison.Ordinal);
        Assert.Contains("jane@example.com", text, StringComparison.Ordinal);
        Assert.Contains($"Fire safety (version 2). SHA-256 {hash}.", text, StringComparison.Ordinal);
        Assert.Contains("Quiz passed at 2026-12-08 01:02:00 UTC / 8 December 2026 14:02:00 NZDT after 3 attempts.", text, StringComparison.Ordinal);
        Assert.Contains("Hygiene (version 1)", text, StringComparison.Ordinal);
        Assert.Contains("Read confirmed at 2026-12-08 01:03:00 UTC", text, StringComparison.Ordinal);
        Assert.Contains(HsAcknowledgementPdf.Declaration.Replace("site's", string.Empty, StringComparison.Ordinal)[..40], text, StringComparison.Ordinal);
        Assert.Contains("2026-12-08 01:05:00 UTC", text, StringComparison.Ordinal);
        Assert.Contains("8 December 2026 14:05:00 NZDT", text, StringComparison.Ordinal);
        Assert.Contains("203.0.113.9", text, StringComparison.Ordinal);
        Assert.Contains("TestAgent/1.0", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-16.7")]
    public void One_attempt_is_singular_and_a_drawn_signature_adds_the_image()
    {
        var version = new AcknowledgedVersion("Fire safety", 1, new string('c', 64), HsCompletion.QuizPassed, Signed, 1);

        var typed = HsAcknowledgementPdf.Build(Details([version]));
        var drawn = HsAcknowledgementPdf.Build(Details([version], SignatureMethod.Drawn));

        Assert.Contains("after 1 attempt.", AllText(typed), StringComparison.Ordinal);
        using var typedDoc = PdfText.Open(typed);
        using var drawnDoc = PdfText.Open(drawn);
        Assert.DoesNotContain(typedDoc.Pages.Cast<PdfSharp.Pdf.PdfPage>(), PdfText.HasImage);
        Assert.Contains(drawnDoc.Pages.Cast<PdfSharp.Pdf.PdfPage>(), PdfText.HasImage);
    }

    [Fact]
    [Trait("AC", "AC-16.9")]
    [Trait("AC", "AC-48.23")]
    public void With_no_versions_it_says_no_documents_were_assigned()
    {
        var text = AllText(HsAcknowledgementPdf.Build(Details([])));

        Assert.Contains("No Health and Safety documents were assigned.", text, StringComparison.Ordinal);
        Assert.Contains("No Health and Safety documents were assigned to me. I will follow the site's food safety and hygiene rules.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("I have read", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-48.23")]
    public void With_a_version_the_declaration_is_unchanged()
    {
        var version = new AcknowledgedVersion("Fire safety", 1, new string('e', 64), HsCompletion.ReadConfirmed, Signed, 0);

        var text = AllText(HsAcknowledgementPdf.Build(Details([version])));

        Assert.Contains(
            "I have read and understood the Health and Safety documents above. I will follow them and the site's food safety and hygiene rules.",
            text, StringComparison.Ordinal);
        Assert.DoesNotContain("assigned to me", text, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-16.7")]
    public void Many_versions_continue_on_further_pages_and_none_is_lost()
    {
        var versions = Enumerable.Range(1, 40)
            .Select(number => new AcknowledgedVersion($"Document {number}", 1, new string('d', 64), HsCompletion.ReadConfirmed, Signed, 0))
            .ToList();

        var pdf = HsAcknowledgementPdf.Build(Details(versions));

        using var document = PdfText.Open(pdf);
        Assert.True(document.PageCount > 1);
        var text = AllText(pdf);
        Assert.All(versions, version => Assert.Contains($"{version.Title} (version 1)", text, StringComparison.Ordinal));
    }
}
