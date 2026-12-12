using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Http;

namespace CoreSuite.Modules.Hr.Features.HsDocuments;

/// <summary>
/// The file of an H&amp;S upload as the PDF that is stored, whatever was uploaded (AC-15.1). A <c>.docx</c> is converted
/// here, before the caller opens its transaction, so no row lock is held while the converter works and a converter
/// failure leaves nothing behind (AC-15.4).
/// </summary>
internal sealed class HsUploadFile : IAsyncDisposable
{
    private const string NotPdfOrWord = "File must be a PDF or a Word document (.docx).";

    private readonly MemoryStream? _converted;

    private HsUploadFile(IFormFile pdf, HsSourceFormat format, MemoryStream? converted)
    {
        Pdf = pdf;
        Format = format;
        _converted = converted;
    }

    /// <summary>The PDF to store: the uploaded file itself, or the converted copy named <c>&lt;original name&gt;.pdf</c>.</summary>
    public IFormFile Pdf { get; }

    public HsSourceFormat Format { get; }

    /// <summary>The upload rules: a PDF or a plain Word document, chosen by name, declared type and content signature.</summary>
    public static void HsFile<T>(IRuleBuilderInitial<T, IFormFile?> rule) => rule
        .NonEmptyNamedFile()
        .Must(file => PdfUploadRules.LooksLikePdf(file!) || DocxUploadRules.LooksLikeDocx(file!)).WithMessage(NotPdfOrWord)
        .Custom((file, context) =>
        {
            if (!DocxUploadRules.LooksLikeDocx(file!))
            {
                return;
            }

            using var content = file!.OpenReadStream();
            if (DocxUploadRules.PackageProblem(content) is { } problem)
            {
                context.AddFailure(problem);
                return;
            }

            // A PDF is not read (GAP-20.1): only a Word file can still carry the sample marker.
            using var again = file.OpenReadStream();
            if (SampleDocument.IsMarked(again))
            {
                context.AddFailure(SampleDocument.Refusal);
            }
        });

    /// <summary>The PDF to store for <paramref name="file"/> (already through <see cref="HsFile{T}"/>), or the 502 when conversion fails.</summary>
    public static async Task<Result<HsUploadFile>> PrepareAsync(IFormFile file, IPdfConverter converter, CancellationToken ct)
    {
        if (!DocxUploadRules.LooksLikeDocx(file))
        {
            return Result.Success(new HsUploadFile(file, HsSourceFormat.Pdf, converted: null));
        }

        byte[] docx;
        await using (var content = file.OpenReadStream())
        {
            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, ct);
            docx = buffer.ToArray();
        }

        byte[] pdf;
        try
        {
            pdf = await converter.ConvertDocxToPdfAsync(docx, ct);
        }
        catch (PdfConversionException)
        {
            return Result.Failure<HsUploadFile>(HsDocumentErrors.ConverterUnavailable);
        }

        // Whatever the converter answered is stored and shown as a PDF, so it must be one.
        if (!pdf.AsSpan().StartsWith("%PDF-"u8))
        {
            return Result.Failure<HsUploadFile>(HsDocumentErrors.ConverterUnavailable);
        }

        var stream = new MemoryStream(pdf);
        var name = PdfName(PdfUploadRules.DisplayName(file));
        return Result.Success(new HsUploadFile(new FormFile(stream, 0, pdf.Length, "file", name), HsSourceFormat.Word, stream));
    }

    /// <summary>The stored name of a converted file: the original name with <c>.pdf</c>; a name that is only <c>.docx</c> becomes <c>document.pdf</c>.</summary>
    internal static string PdfName(string originalName)
    {
        var stem = Path.GetFileNameWithoutExtension(originalName).Trim();
        return (stem.Length == 0 ? "document" : stem) + ".pdf";
    }

    public ValueTask DisposeAsync() => _converted?.DisposeAsync() ?? ValueTask.CompletedTask;
}
