using System.Text;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.CandidatePortal.UploadCandidateDocument;
using Microsoft.AspNetCore.Http;

namespace CoreSuite.UnitTests;

/// <summary>The file rules of an upload, checked through the candidate upload validator that applies them.</summary>
public class PdfUploadRulesTests
{
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7 content");

    private static UploadCandidateDocumentRequest Request(string fileName, string contentType = "application/pdf", byte[]? content = null)
    {
        var bytes = content ?? Pdf;
        var file = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType,
        };
        return new UploadCandidateDocumentRequest { File = file, DocumentTypeId = DocumentTypeIds.IdDocs };
    }

    [Theory]
    [InlineData("evil\r\nSet-Cookie: x=1.pdf")]
    [InlineData("line\nbreak.pdf")]
    [InlineData("carriage\rreturn.pdf")]
    [InlineData("tab\tname.pdf")]
    [InlineData("nul\0name.pdf")]
    [InlineData("bell\aname.pdf")]
    [InlineData("escape\u001bname.pdf")]
    [InlineData("delete\u007fname.pdf")]
    [InlineData("c1\u0085control.pdf")]
    [InlineData("C:\\folder\r\n\\passport.pdf")]
    public void A_file_name_with_a_control_character_is_refused(string fileName)
    {
        var result = new UploadCandidateDocumentValidator().Validate(Request(fileName));

        var failure = Assert.Single(result.Errors);
        Assert.Equal("File", failure.PropertyName);
        Assert.Equal("File name must not contain control characters.", failure.ErrorMessage);
    }

    [Theory]
    [InlineData("passport.pdf")]
    [InlineData("Résumé 2026 – final (v2).PDF")]
    [InlineData("日本語のファイル.pdf")]
    [InlineData("C:\\Users\\jane\\passport.pdf")]
    public void An_ordinary_file_name_is_accepted(string fileName)
    {
        Assert.True(new UploadCandidateDocumentValidator().Validate(Request(fileName)).IsValid);
    }

    [Fact]
    public void A_file_name_longer_than_the_column_is_refused()
    {
        var atLimit = new string('n', Document.FileNameMaxLength - 4) + ".pdf";

        Assert.True(new UploadCandidateDocumentValidator().Validate(Request(atLimit)).IsValid);
        var failure = Assert.Single(new UploadCandidateDocumentValidator().Validate(Request("n" + atLimit)).Errors);
        Assert.Equal("File name must be at most 255 characters.", failure.ErrorMessage);
    }

    [Theory]
    [InlineData("passport.txt", "application/pdf")]
    [InlineData("passport.pdf", "text/plain")]
    public void A_wrong_extension_or_declared_type_is_refused(string fileName, string contentType)
    {
        var failure = Assert.Single(new UploadCandidateDocumentValidator().Validate(Request(fileName, contentType)).Errors);

        Assert.Equal("File must be a PDF.", failure.ErrorMessage);
    }

    [Fact]
    public void Content_without_the_pdf_signature_is_refused()
    {
        var request = Request("passport.pdf", content: Encoding.ASCII.GetBytes("<html>not a pdf</html>"));

        var failure = Assert.Single(new UploadCandidateDocumentValidator().Validate(request).Errors);

        Assert.Equal("File must be a PDF.", failure.ErrorMessage);
    }
}
