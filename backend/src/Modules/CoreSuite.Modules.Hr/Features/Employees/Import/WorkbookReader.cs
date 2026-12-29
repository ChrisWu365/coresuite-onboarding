using System.IO.Compression;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>
/// Reads the first visible worksheet of an uploaded <c>.xlsx</c>. The file is untrusted: the package limits are applied before
/// anything is unpacked into memory, parts are read as streams, and no formula is evaluated and no link followed.
/// </summary>
internal static class WorkbookReader
{
    public const long MaxUnpackedBytes = 20L * 1024 * 1024;
    public const int MaxColumns = 100;
    public const int MaxDataRows = 500;
    public const int MaxTextLength = 1024;

    private const string MainPartType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml";

    // A workbook or template with macros (.xlsm, .xltm) declares one of these.
    private const string MacroEnabled = ".macroEnabled.main+xml";

    public static Result<SheetContent> Read(byte[] content)
    {
        // An encrypted .xlsx and an old .xls are both OLE compound files, not ZIP archives.
        if (content.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xD0, 0xCF, 0x11, 0xE0]))
        {
            return Result.Failure<SheetContent>(ImportErrors.Protected);
        }

        if (!content.AsSpan().StartsWith("PK\u0003\u0004"u8))
        {
            return Result.Failure<SheetContent>(ImportErrors.NotXlsx);
        }

        try
        {
            EnsureAcceptablePackage(content);
            using var stream = new MemoryStream(content, writable: false);
            using var document = SpreadsheetDocument.Open(stream, isEditable: false);
            return Result.Success(ReadWorkbook(document));
        }
        catch (DomainException refused)
        {
            return Result.Failure<SheetContent>(refused.Error);
        }
        // What the ZIP reader, the XML reader and the Open XML SDK throw for a broken package.
        // The last three are what reading a broken cell or shared string throws.
        catch (Exception exception) when (PackageReading.CannotRead(exception)
            || exception is KeyNotFoundException or OverflowException or InvalidCastException)
        {
            return Result.Failure<SheetContent>(ImportErrors.Damaged);
        }
    }

    private static void EnsureAcceptablePackage(byte[] content)
    {
        using var archive = new ZipArchive(new MemoryStream(content, writable: false), ZipArchiveMode.Read);
        if (archive.Entries.Count > OfficePackageLimits.MaxEntries)
        {
            throw new DomainException(ImportErrors.UnpackedTooLarge);
        }

        if (archive.Entries.Any(entry => entry.FullName.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainException(ImportErrors.Macros);
        }

        if (OfficePackageLimits.UnpacksBeyond(archive, MaxUnpackedBytes))
        {
            throw new DomainException(ImportErrors.UnpackedTooLarge);
        }

        OfficePackageLimits.CheckPackageXml(archive, XmlLimits.Spreadsheet);
        if (archive.GetEntry("[Content_Types].xml") is not { } entry)
        {
            throw new DomainException(ImportErrors.NotXlsx);
        }

        var types = OfficePackageLimits.LoadSmallXml(entry) ?? throw new DomainException(ImportErrors.Damaged);
        var declared = types.Descendants().Select(element => (string?)element.Attribute("ContentType")).ToList();
        if (declared.Exists(type => type?.EndsWith(MacroEnabled, StringComparison.OrdinalIgnoreCase) == true))
        {
            throw new DomainException(ImportErrors.Macros);
        }

        if (!declared.Contains(MainPartType))
        {
            throw new DomainException(ImportErrors.NotXlsx);
        }
    }

    private static SheetContent ReadWorkbook(SpreadsheetDocument document)
    {
        var workbook = document.WorkbookPart ?? throw new DomainException(ImportErrors.Damaged);
        if (workbook.ContentType != MainPartType)
        {
            throw new DomainException(ImportErrors.NotXlsx);
        }

        var date1904 = false;
        var visible = new List<string>();
        using (var reader = OpenXmlReader.Create(Checked(workbook)))
        {
            while (reader.Read())
            {
                if (reader.IsStartElement && reader.ElementType == typeof(WorkbookProperties))
                {
                    date1904 = Attribute(reader, "date1904") is "1" or "true";
                }
                else if (reader.IsStartElement && reader.ElementType == typeof(Sheet)
                    && Attribute(reader, "state") is null or "visible")
                {
                    visible.Add(Attribute(reader, "id") ?? throw new DomainException(ImportErrors.Damaged));
                }
            }
        }

        // Read once: a file may hold as many sheets and relationships as its size allows, so a search per sheet costs their product.
        var parts = workbook.Parts.ToDictionary(pair => pair.RelationshipId, pair => pair.OpenXmlPart, StringComparer.Ordinal);
        foreach (var id in visible)
        {
            var part = parts.GetValueOrDefault(id) ?? throw new DomainException(ImportErrors.Damaged);
            // A chart sheet is passed over.
            if (part is WorksheetPart worksheet)
            {
                var shared = workbook.SharedStringTablePart is { } table ? Checked(table) : null;
                return new SheetContent(SheetReader.Rows(Checked(worksheet), shared), date1904);
            }
        }

        throw new DomainException(ImportErrors.NoRows);
    }

    // Every part that is parsed comes through here, taken from the opened package: an attacker chooses names and content types.
    private static TPart Checked<TPart>(TPart part)
        where TPart : OpenXmlPart
    {
        OfficeXmlGuard.Check(() => part.GetStream(FileMode.Open, FileAccess.Read), XmlLimits.Spreadsheet);
        return part;
    }

    public static string? Attribute(OpenXmlReader reader, string name) =>
        reader.Attributes.FirstOrDefault(attribute => attribute.LocalName == name).Value;
}
