using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.CandidatePortal.UploadCandidateDocument;
using Microsoft.AspNetCore.Http;

namespace CoreSuite.UnitTests;

/// <summary>The right-to-work proof may be a PDF, JPEG or PNG; every other document type stays a PDF.</summary>
public class ProofUploadRulesTests
{
    private static readonly byte[] Pdf = [.. "%PDF-1.7 x"u8];
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];

    private static UploadCandidateDocumentRequest Request(byte[] content, string fileName, string contentType, short type = DocumentTypeIds.RightToWork)
    {
        var file = new FormFile(new MemoryStream(content), 0, content.Length, "file", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType,
        };
        return new UploadCandidateDocumentRequest { File = file, DocumentTypeId = type };
    }

    [Theory]
    [Trait("AC", "AC-10.10")]
    [InlineData("passport.pdf", "application/pdf", "pdf")]
    [InlineData("passport.JPG", "image/jpeg", "jpeg")]
    [InlineData("passport.jpeg", "IMAGE/JPEG", "jpeg")]
    [InlineData("licence.png", "image/png", "png")]
    public void A_pdf_jpeg_or_png_is_accepted_as_the_proof(string fileName, string contentType, string kind)
    {
        var content = kind switch { "pdf" => Pdf, "jpeg" => Jpeg, _ => Png };

        Assert.True(new UploadCandidateDocumentValidator().Validate(Request(content, fileName, contentType)).IsValid);
    }

    [Theory]
    [Trait("AC", "AC-10.10")]
    [InlineData("passport.jpg", "image/png", "jpeg")] // name and declared type disagree
    [InlineData("passport.png", "image/png", "jpeg")] // signature is another format than declared
    [InlineData("passport.jpg", "image/jpeg", "png")]
    [InlineData("passport.pdf", "application/pdf", "png")]
    [InlineData("passport.gif", "image/gif", "png")]
    [InlineData("passport.png", "application/octet-stream", "png")]
    [InlineData("passport.exe", "image/png", "png")]
    [InlineData("passport.png", "image/png", "text")]
    public void Anything_else_is_refused_with_one_message(string fileName, string contentType, string kind)
    {
        var content = kind switch { "jpeg" => Jpeg, "png" => Png, _ => "plain text"u8.ToArray() };

        var failure = Assert.Single(new UploadCandidateDocumentValidator().Validate(Request(content, fileName, contentType)).Errors);

        Assert.Equal("File must be a PDF, JPEG or PNG.", failure.ErrorMessage);
    }

    [Fact]
    [Trait("AC", "AC-10.10")]
    public void The_size_cap_and_the_empty_file_rules_apply_to_the_proof_too()
    {
        var empty = new UploadCandidateDocumentValidator().Validate(Request([], "passport.png", "image/png"));
        var big = new byte[(10 * 1024 * 1024) + 1];
        Png.CopyTo(big, 0);
        var tooBig = new UploadCandidateDocumentValidator().Validate(Request(big, "passport.png", "image/png"));

        Assert.Equal("File is empty.", Assert.Single(empty.Errors).ErrorMessage);
        Assert.Equal("File must be at most 10 MB.", Assert.Single(tooBig.Errors).ErrorMessage);
    }

    [Fact]
    [Trait("AC", "AC-10.10")]
    public void Other_document_types_still_accept_only_a_pdf()
    {
        var image = new UploadCandidateDocumentValidator().Validate(Request(Png, "passport.png", "image/png", DocumentTypeIds.IdDocs));
        var pdf = new UploadCandidateDocumentValidator().Validate(Request(Pdf, "passport.pdf", "application/pdf", DocumentTypeIds.IdDocs));

        Assert.Equal("File must be a PDF.", Assert.Single(image.Errors).ErrorMessage);
        Assert.True(pdf.IsValid);
    }
}
