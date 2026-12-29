using System.IO.Compression;
using System.Xml;
using CoreSuite.Modules.Hr.ContractTemplates;
using FluentValidation;
using Microsoft.AspNetCore.Http;

namespace CoreSuite.Modules.Hr.Features.Documents;

/// <summary>What an uploaded contract template must look like as a file (AC-12.8); the tags inside are checked separately.</summary>
internal static class DocxUploadRules
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    /// <summary>A plain Word document; a macro-enabled one (<c>.docm</c>) declares another main part type.</summary>
    public const string MainPartType = ContentType + ".main+xml";

    public const int MaxEntries = OfficePackageLimits.MaxEntries;

    /// <summary>Measured while reading, never taken from the sizes the archive declares about itself.</summary>
    public const long MaxUnpackedBytes = 50L * 1024 * 1024;

    private const string NotADocx = "File must be a Word document (.docx).";

    private const string Corrupt = "The file is not a valid Word document.";

    private const string Macros = "Macro-enabled Word files are not accepted; save the template as a plain .docx.";

    private const string ExternalLink = "Word document must not link to external content.";

    private const string HyperlinkType = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink";

    private const string TooBig = "The file is too large when unpacked.";

    /// <param name="rule">The <c>file</c> rule.</param>
    /// <param name="parsing">The gate the file is parsed through; the rule is therefore asynchronous.</param>
    /// <param name="rejectSample">True where the file becomes stored content: a file that still carries the sample marker is refused (AC-20.7). A preview stores nothing and allows it.</param>
    public static void DocxFile<T>(this IRuleBuilderInitial<T, IFormFile?> rule, OfficeParsing parsing, bool rejectSample = false) => rule
        .NonEmptyNamedFile()
        .Must(file => HasDocxNameAndType(file!)).WithMessage(NotADocx)
        // The name and the declared type are whatever the client says; the content decides.
        .Must(file => HasZipSignature(file!)).WithMessage(NotADocx)
        .CustomAsync(async (file, context, ct) =>
        {
            if (await parsing.DocxUploadProblemAsync(file!, rejectSample, ct) is { } problem)
            {
                context.AddFailure(problem);
            }
        });

    /// <summary>Why the package is not an acceptable Word document, or null when it is. Reads the whole archive once.</summary>
    public static string? PackageProblem(Stream content)
    {
        try
        {
            using var archive = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true);
            if (archive.Entries.Count > MaxEntries)
            {
                return TooBig;
            }

            if (archive.Entries.Any(entry => entry.FullName.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase)))
            {
                return Macros;
            }

            if (OfficePackageLimits.UnpacksBeyond(archive, MaxUnpackedBytes))
            {
                return TooBig;
            }

            // Before anything parses the content types or a relationship file.
            OfficePackageLimits.CheckPackageXml(archive, XmlLimits.Word);
            if ((MainPartProblem(archive) ?? ExternalLinkProblem(archive)) is { } problem)
            {
                return problem;
            }

            content.Position = 0;
            DocxTemplate.CheckParts(content);
            return null;
        }
        catch (Exception exception) when (exception is InvalidDataException or XmlException or NotSupportedException or IOException)
        {
            return Corrupt;
        }
    }

    private static string? MainPartProblem(ZipArchive archive)
    {
        if (archive.GetEntry("[Content_Types].xml") is not { } types || archive.GetEntry("word/document.xml") is null)
        {
            return NotADocx;
        }

        if (OfficePackageLimits.LoadSmallXml(types) is not { } typesXml)
        {
            return Corrupt;
        }

        // The type of a part is its Override, else the Default of its extension (OPC); the Open XML SDK, unlike Word,
        // writes the main part as the Default of "xml" when no other part uses that extension.
        var main = typesXml.Descendants()
            .FirstOrDefault(element => element.Name.LocalName == "Override" && (string?)element.Attribute("PartName") == "/word/document.xml")
            ?? typesXml.Descendants()
                .FirstOrDefault(element => element.Name.LocalName == "Default"
                    && string.Equals((string?)element.Attribute("Extension"), "xml", StringComparison.OrdinalIgnoreCase));
        return (string?)main?.Attribute("ContentType") switch
        {
            MainPartType => null,
            { } type when type.Contains("macroEnabled", StringComparison.OrdinalIgnoreCase) => Macros,
            _ => NotADocx,
        };
    }

    /// <summary>
    /// The converter (LibreOffice) would fetch a linked image, attached template or OLE link while rendering the preview,
    /// so any external relationship except a plain hyperlink is refused.
    /// </summary>
    private static string? ExternalLinkProblem(ZipArchive archive)
    {
        foreach (var entry in archive.Entries.Where(entry => entry.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)))
        {
            if (OfficePackageLimits.LoadSmallXml(entry) is not { } relationships)
            {
                return Corrupt;
            }

            if (relationships.Descendants().Any(element => element.Name.LocalName == "Relationship"
                && string.Equals((string?)element.Attribute("TargetMode"), "External", StringComparison.OrdinalIgnoreCase)
                && !string.Equals((string?)element.Attribute("Type"), HyperlinkType, StringComparison.OrdinalIgnoreCase)))
            {
                return ExternalLink;
            }
        }

        return null;
    }

    /// <summary>Whether the name, the declared type and the first bytes say Word (<c>.docx</c>); the package is checked separately.</summary>
    public static bool LooksLikeDocx(IFormFile file) => HasDocxNameAndType(file) && HasZipSignature(file);

    private static bool HasDocxNameAndType(IFormFile file) =>
        PdfUploadRules.DisplayName(file).EndsWith(".docx", StringComparison.OrdinalIgnoreCase)
        && string.Equals(file.ContentType, ContentType, StringComparison.OrdinalIgnoreCase);

    private static bool HasZipSignature(IFormFile file)
    {
        ReadOnlySpan<byte> signature = [0x50, 0x4B, 0x03, 0x04];
        Span<byte> head = stackalloc byte[signature.Length];
        using var content = file.OpenReadStream();
        return content.ReadAtLeast(head, head.Length, throwOnEndOfStream: false) == head.Length && head.SequenceEqual(signature);
    }
}
