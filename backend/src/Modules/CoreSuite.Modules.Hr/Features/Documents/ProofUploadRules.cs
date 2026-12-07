using FluentValidation;
using Microsoft.AspNetCore.Http;

namespace CoreSuite.Modules.Hr.Features.Documents;

/// <summary>
/// What a right-to-work proof (passport, driver licence, visa letter) may be: a PDF, a JPEG or a PNG, judged by file
/// name, declared content type and file signature, within the shared size cap.
/// </summary>
internal static class ProofUploadRules
{
    public const string JpegContentType = "image/jpeg";

    public const string PngContentType = "image/png";

    private const string NotAProof = "File must be a PDF, JPEG or PNG.";

    private static readonly byte[] PdfSignature = "%PDF-"u8.ToArray();
    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    // Content type, the file name extensions that go with it, and the bytes every such file starts with.
    private static readonly (string ContentType, string[] Extensions, byte[] Signature)[] Formats =
    [
        (PdfUploadRules.ContentType, [".pdf"], PdfSignature),
        (JpegContentType, [".jpg", ".jpeg"], JpegSignature),
        (PngContentType, [".png"], PngSignature),
    ];

    public static void ProofFile<T>(this IRuleBuilderInitial<T, IFormFile?> rule) => rule
        .NonEmptyNamedFile()
        .Must(file => DeclaredFormat(file!) is not null).WithMessage(NotAProof)
        .Must(file => HasSignature(file!, DeclaredFormat(file!)!.Value.Signature)).WithMessage(NotAProof);

    /// <summary>The content type of an accepted upload, read from its signature (the declared type is the client's word).</summary>
    public static string ContentTypeOf(IFormFile file) => Formats.First(format => HasSignature(file, format.Signature)).ContentType;

    // The format the name and the declared content type agree on, or null.
    private static (string ContentType, string[] Extensions, byte[] Signature)? DeclaredFormat(IFormFile file)
    {
        var name = PdfUploadRules.DisplayName(file);
        foreach (var format in Formats)
        {
            if (string.Equals(file.ContentType, format.ContentType, StringComparison.OrdinalIgnoreCase)
                && format.Extensions.Any(extension => name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)))
            {
                return format;
            }
        }

        return null;
    }

    private static bool HasSignature(IFormFile file, byte[] signature)
    {
        Span<byte> head = stackalloc byte[signature.Length];
        using var content = file.OpenReadStream();
        return content.ReadAtLeast(head, head.Length, throwOnEndOfStream: false) == head.Length && head.SequenceEqual(signature);
    }
}
