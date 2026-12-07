using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.CandidatePortal.SignAgreement;
using PdfSharp.Pdf.IO;

namespace CoreSuite.UnitTests;

public class AgreementSealerTests
{
    [Trait("AC", "AC-14.2")]
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Sealing_adds_one_page_and_stamps_the_footer_on_every_agreement_page(int pages)
    {
        var details = SealerKit.Details();

        using var sealedPdf = PdfText.Open(AgreementSealer.Seal(SealerKit.UnsignedPdf(pages), details));

        Assert.Equal(pages + 1, sealedPdf.PageCount);
        for (var index = 0; index < pages; index++)
        {
            var text = PdfText.Text(sealedPdf.Pages[index]);
            // The original page text is kept and the footer names the signer and the NZ date (1:05 UTC on 8 Dec is 14:05 NZDT).
            Assert.Contains($"Agreement page {index + 1}", text);
            Assert.Contains("Signed electronically by Jane Mary Doe on 8 December 2026, see Certificate of Completion", text);
        }

        Assert.DoesNotContain("Signed electronically", PdfText.Text(sealedPdf.Pages[pages]));
    }

    [Trait("AC", "AC-14.3")]
    [Fact]
    public void The_certificate_page_states_every_required_field_for_a_typed_signature()
    {
        var details = SealerKit.Details();

        using var sealedPdf = PdfText.Open(AgreementSealer.Seal(SealerKit.UnsignedPdf(2), details));
        var certificate = PdfText.Text(sealedPdf.Pages[2]);

        Assert.Contains("Certificate of Completion", certificate);
        Assert.Contains("Individual Employment Agreement", certificate);
        Assert.Contains("Jane Mary Doe", certificate);
        Assert.Contains("jane@example.com", certificate);
        Assert.Contains("2026-12-08 01:05:09 UTC", certificate);
        Assert.Contains("8 December 2026 14:05:09 NZDT", certificate);
        Assert.Contains("203.0.113.7", certificate);
        Assert.Contains("Mozilla/5.0 Test", certificate);
        Assert.Contains("Contract and Commercial Law Act 2017", certificate);
        Assert.Contains("Consent given", certificate);
        Assert.Contains("Typed", certificate);
        Assert.Contains(details.UnsignedSha256, certificate);
        Assert.Contains(details.ContractId.ToString(), certificate);
        Assert.False(PdfText.HasImage(sealedPdf.Pages[2]));
    }

    [Trait("AC", "AC-14.3")]
    [Fact]
    public void A_drawn_signature_is_placed_on_the_certificate_as_an_image()
    {
        var details = SealerKit.Details(SignatureMethod.Drawn);

        using var sealedPdf = PdfText.Open(AgreementSealer.Seal(SealerKit.UnsignedPdf(1), details));

        Assert.Contains("Drawn", PdfText.Text(sealedPdf.Pages[1]));
        Assert.True(PdfText.HasImage(sealedPdf.Pages[1]));
        Assert.False(PdfText.HasImage(sealedPdf.Pages[0]));
    }

    [Trait("AC", "AC-14.3")]
    [Fact]
    public void A_winter_signing_shows_nzst_and_a_long_user_agent_wraps_without_losing_text()
    {
        var userAgent = string.Join(' ', Enumerable.Range(1, 30).Select(number => $"Browser/{number}.0")) + " " + new string('x', 100);
        var details = SealerKit.Details(userAgent: userAgent) with { SignedAt = new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero) };

        using var sealedPdf = PdfText.Open(AgreementSealer.Seal(SealerKit.UnsignedPdf(1), details));
        var lines = PdfText.Lines(sealedPdf.Pages[1]);

        Assert.Contains("1 July 2026 12:00:00 NZST", PdfText.Text(sealedPdf.Pages[1]));
        // Wrapped into several lines, and nothing dropped: the pieces joined back contain the original text.
        Assert.True(lines.Count(line => userAgent.Replace(" ", string.Empty).Contains(line.Replace(" ", string.Empty), StringComparison.Ordinal)) > 3);
        Assert.Contains(userAgent.Replace(" ", string.Empty), string.Concat(lines).Replace(" ", string.Empty), StringComparison.Ordinal);
    }

    [Trait("AC", "AC-14.3")]
    [Fact]
    public void A_huge_user_agent_is_cut_to_what_the_record_keeps_and_the_signature_stays_on_the_page()
    {
        var details = SealerKit.Details(SignatureMethod.Drawn, userAgent: string.Join(' ', Enumerable.Repeat("Mozilla/5.0", 1000)));

        using var sealedPdf = PdfText.Open(AgreementSealer.Seal(SealerKit.UnsignedPdf(1), details));

        Assert.Equal(2, sealedPdf.PageCount);
        Assert.True(PdfText.HasImage(sealedPdf.Pages[1]));
        var shown = string.Concat(PdfText.Lines(sealedPdf.Pages[1])).Replace(" ", string.Empty);
        Assert.Contains(details.UserAgent[..ContractSignature.UserAgentMaxLength].Replace(" ", string.Empty), shown, StringComparison.Ordinal);
        Assert.DoesNotContain(details.UserAgent.Replace(" ", string.Empty)[..(ContractSignature.UserAgentMaxLength + 100)], shown, StringComparison.Ordinal);
    }

    [Trait("AC", "AC-14.7")]
    [Theory]
    [InlineData("not a pdf at all")]
    [InlineData("")]
    public void A_file_that_is_not_a_readable_pdf_makes_sealing_throw(string content)
    {
        Assert.ThrowsAny<Exception>(() => AgreementSealer.Seal(System.Text.Encoding.ASCII.GetBytes(content), SealerKit.Details()));
    }

    [Trait("AC", "AC-14.4")]
    [Fact]
    public void The_sealed_bytes_are_a_valid_pdf_whose_hash_differs_from_the_unsigned_one()
    {
        var unsigned = SealerKit.UnsignedPdf(1);

        var sealedBytes = AgreementSealer.Seal(unsigned, SealerKit.Details());

        Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(sealedBytes, 0, 5));
        Assert.NotEqual(System.Security.Cryptography.SHA256.HashData(unsigned), System.Security.Cryptography.SHA256.HashData(sealedBytes));
        using var document = PdfReader.Open(new MemoryStream(sealedBytes), PdfDocumentOpenMode.Import);
        Assert.Equal(2, document.PageCount);
    }
}
