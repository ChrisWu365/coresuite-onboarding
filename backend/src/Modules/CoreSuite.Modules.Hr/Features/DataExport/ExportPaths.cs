using System.Globalization;

namespace CoreSuite.Modules.Hr.Features.DataExport;

/// <summary>A file of the company as the export names it.</summary>
internal sealed record ExportFile(Guid DocumentId, string StorageKey, string Path);

/// <summary>A stored file and who it belongs to; an employee wins over a candidate, none means a file of the company.</summary>
internal sealed record ExportFileSource(
    Guid DocumentId, string StorageKey, short TypeId, string OriginalName, string ContentType,
    (Guid Id, string Name)? Employee, (Guid Id, string Name)? Candidate);

/// <summary>Paths inside the ZIP (AC-51.6): a name a person typed can neither leave its folder nor be refused by Windows.</summary>
public static class ExportPaths
{
    public const int PersonNameMaxLength = 60;

    public const int FileNameMaxLength = 80;

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>One part of a path: safe characters, no dot or blank at an end, not a device name, cut to <paramref name="maxLength"/>.</summary>
    public static string Segment(string text, int maxLength)
    {
        var clean = string.Concat(text.Select(character => Refused(character) ? '_' : character));
        if (clean.Length > maxLength)
        {
            // Never through the middle of a surrogate pair.
            clean = clean[..(char.IsHighSurrogate(clean[maxLength - 1]) ? maxLength - 1 : maxLength)];
        }

        clean = clean.Trim(' ', '.');
        if (clean.Length == 0)
        {
            return "unnamed";
        }

        return Reserved.Contains(clean.Split('.')[0].TrimEnd()) ? "_" + clean : clean;
    }

    /// <summary>The path of every file; two that would be equal (Windows ignores case) get a number.</summary>
    internal static IReadOnlyList<ExportFile> For(IEnumerable<ExportFileSource> sources)
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var files = new List<ExportFile>();
        foreach (var source in sources)
        {
            var kind = ExportCatalogue.DocumentKinds.GetValueOrDefault(source.TypeId, "Other");
            var original = Segment(Path.GetFileNameWithoutExtension(source.OriginalName), FileNameMaxLength);
            var stem = $"{Folder(source, kind)}/{Segment(kind, PersonNameMaxLength)} - {original} {Tail(source.DocumentId)}";
            var extension = Extension(source.ContentType);
            var path = stem + extension;
            for (var number = 2; !taken.Add(path); number++)
            {
                path = string.Create(CultureInfo.InvariantCulture, $"{stem} ({number}){extension}");
            }

            files.Add(new ExportFile(source.DocumentId, source.StorageKey, path));
        }

        return files;
    }

    private static string Folder(ExportFileSource source, string kind) => source switch
    {
        { Employee: { } employee } => $"files/employees/{Segment(employee.Name, PersonNameMaxLength)} {Tail(employee.Id)}",
        { Candidate: { } candidate } => $"files/candidates/{Segment(candidate.Name, PersonNameMaxLength)} {Tail(candidate.Id)}",
        _ => $"files/company/{Segment(kind, PersonNameMaxLength)}",
    };

    private static string Tail(Guid id) => id.ToString("N")[^12..];

    private static string Extension(string contentType) => contentType switch
    {
        "application/pdf" => ".pdf",
        "image/jpeg" => ".jpg",
        "image/png" => ".png",
        DocxContentType => ".docx",
        _ => ".bin",
    };

    private const string DocxContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    // Control and format characters (bidirectional marks reorder a name), and what Windows refuses.
    private static bool Refused(char character) =>
        char.IsControl(character) || char.GetUnicodeCategory(character) == UnicodeCategory.Format || "<>:\"/\\|?*".Contains(character, StringComparison.Ordinal);
}
