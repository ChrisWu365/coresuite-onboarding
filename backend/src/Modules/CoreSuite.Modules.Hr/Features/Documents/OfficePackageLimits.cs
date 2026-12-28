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
