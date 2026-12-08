using CoreSuite.Modules.Hr.Documents;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Http;

namespace CoreSuite.Modules.Hr.Features.Documents;

/// <summary>What an uploaded document must look like, wherever it is uploaded from.</summary>
internal static class PdfUploadRules
{
    public const long MaxFileBytes = IFileStorageService.MaxContentBytes;

    /// <summary>Request body limit of an upload endpoint: the file plus room for the multipart framing and fields.</summary>
    public const long MaxRequestBytes = MaxFileBytes + (64 * 1024);

    public const string ContentType = "application/pdf";

    private const string NotAPdf = "File must be a PDF.";

    public static void PdfFile<T>(this IRuleBuilderInitial<T, IFormFile?> rule) => rule
        .NonEmptyNamedFile()
        .Must(file => HasPdfNameAndType(file!)).WithMessage(NotAPdf)
        // The name and the declared type are whatever the client says; the content decides.
        .Must(file => HasPdfSignature(file!)).WithMessage(NotAPdf);

    /// <summary>The checks every upload shares, whatever its format: present, not empty, within the size cap, a sane file name.</summary>
    public static IRuleBuilderOptions<T, IFormFile?> NonEmptyNamedFile<T>(this IRuleBuilderInitial<T, IFormFile?> rule) => rule
        .Cascade(CascadeMode.Stop)
        .NotNull().WithMessage("File is required.")
        .Must(file => file!.Length > 0).WithMessage("File is empty.")
        .Must(file => file!.Length <= MaxFileBytes).WithMessage("File must be at most 10 MB.")
        // The name is stored, shown in the admin UI and sent back in the Content-Disposition header of a download.
        // Line breaks and other control characters have no place in a file name and are how headers and logs get forged.
        .Must(file => !file!.FileName.Any(char.IsControl)).WithMessage("File name must not contain control characters.")
        .Must(file => DisplayName(file!).Length is > 0 and <= Document.FileNameMaxLength)
        .WithMessage($"File name must be at most {Document.FileNameMaxLength} characters.");

    /// <summary>
    /// The client's file name without any directory part (some browsers send a full Windows path, which
    /// <see cref="Path.GetFileName(string)"/> does not split on Linux). Display only; never used to build a path.
    /// </summary>
    public static string DisplayName(IFormFile file) => Path.GetFileName(file.FileName.Replace('\\', '/')).Trim();

    /// <summary>Whether the name, the declared type and the content all say PDF (the checks of <see cref="PdfFile{T}"/>).</summary>
    public static bool LooksLikePdf(IFormFile file) => HasPdfNameAndType(file) && HasPdfSignature(file);

    private static bool HasPdfNameAndType(IFormFile file) =>
        DisplayName(file).EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
        && string.Equals(file.ContentType, ContentType, StringComparison.OrdinalIgnoreCase);

    private static bool HasPdfSignature(IFormFile file)
    {
        var signature = "%PDF-"u8;
        Span<byte> head = stackalloc byte[signature.Length];
        using var content = file.OpenReadStream();
        return content.ReadAtLeast(head, head.Length, throwOnEndOfStream: false) == head.Length && head.SequenceEqual(signature);
    }
}
