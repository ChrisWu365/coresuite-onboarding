using CoreSuite.Modules.Hr.Features.HsDocuments;

namespace CoreSuite.UnitTests;

public class HsUploadFileTests
{
    [Theory]
    [InlineData("Fire Safety.docx", "Fire Safety.pdf")]
    [InlineData("a.b.DOCX", "a.b.pdf")]
    [InlineData(".docx", "document.pdf")]
    [InlineData(" .docx", "document.pdf")]
    [Trait("AC", "AC-15.1")]
    public void The_converted_name_is_the_original_stem_with_pdf_and_never_just_the_extension(string original, string expected) =>
        Assert.Equal(expected, HsUploadFile.PdfName(original));
}
