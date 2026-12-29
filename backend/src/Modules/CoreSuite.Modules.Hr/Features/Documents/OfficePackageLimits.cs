using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace CoreSuite.Modules.Hr.Features.Documents;

/// <summary>
/// The limits of an uploaded Office package (<c>.docx</c>, <c>.xlsx</c>). The package is untrusted, so sizes are measured while
/// reading and never taken from what the archive declares about itself.
/// </summary>
internal static class OfficePackageLimits
{
    public const int MaxEntries = 1000;

    /// <summary>Over all relationship files of one package: the library keeps every relationship it reads.</summary>
    public const int MaxRelationships = 50_000;

    private const long MaxSmallXmlBytes = 1024 * 1024;

    /// <summary>Whether unpacking the whole archive gives more than <paramref name="maxUnpackedBytes"/>; stops reading there.</summary>
    public static bool UnpacksBeyond(ZipArchive archive, long maxUnpackedBytes)
    {
        var remaining = maxUnpackedBytes;
        foreach (var entry in archive.Entries)
        {
            using var stream = entry.Open();
            remaining -= CountBounded(stream, remaining, sink: null);
            if (remaining < 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Checks what the Open XML library parses when it opens a package (the content types and every relationship file), so
    /// call it before that, and before <see cref="LoadSmallXml"/>. Throws <see cref="XmlException"/> to refuse.
    /// </summary>
    public static void CheckPackageXml(ZipArchive archive, XmlLimits limits)
    {
        var relationships = 0;
        foreach (var entry in archive.Entries)
        {
            // The library also puts a part together from "pieces", under names no rule here would recognise; Office writes none.
            if (entry.FullName.EndsWith(".piece", StringComparison.OrdinalIgnoreCase))
            {
                throw new XmlException("A part of the package is stored in pieces.");
            }

            if (entry.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase))
            {
                // The root element is not a relationship.
                relationships += OfficeXmlGuard.Check(entry.Open, limits).Elements - 1;
                if (relationships > MaxRelationships)
                {
                    throw new XmlException("The package has too many relationships.");
                }
            }
            else if (entry.FullName.Equals("[Content_Types].xml", StringComparison.OrdinalIgnoreCase))
            {
                OfficeXmlGuard.Check(entry.Open, limits);
            }
        }
    }

    /// <summary>Parses a small XML part of the package, or null when it is over the size bound.</summary>
    public static XDocument? LoadSmallXml(ZipArchiveEntry entry)
    {
        using var buffer = new MemoryStream();
        using (var stream = entry.Open())
        {
            if (CountBounded(stream, MaxSmallXmlBytes, buffer) > MaxSmallXmlBytes)
            {
                return null;
            }
        }

        buffer.Position = 0;
        // No DTD and no external resolver: the file is untrusted.
        using var reader = XmlReader.Create(buffer, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        return XDocument.Load(reader);
    }

    /// <summary>
    /// Reads <paramref name="source"/> to its end, or until more than <paramref name="limit"/> bytes were read (the rest
    /// is then never read), copying into <paramref name="sink"/> when given. Returns the bytes read: over the limit means refused.
    /// </summary>
    private static long CountBounded(Stream source, long limit, Stream? sink)
    {
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            total += read;
            if (total > limit)
            {
                return total;
            }

            sink?.Write(buffer, 0, read);
        }

        return total;
    }
}
