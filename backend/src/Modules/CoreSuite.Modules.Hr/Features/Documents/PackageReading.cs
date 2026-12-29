using System.Xml;
using DocumentFormat.OpenXml.Packaging;

namespace CoreSuite.Modules.Hr.Features.Documents;

/// <summary>The library could not open an Office package or follow one of its relationships.</summary>
internal sealed class PackageUnreadableException(Exception inner) : Exception("The package cannot be read.", inner);

/// <summary>
/// The one definition of "the library cannot read this package". The ZIP reader, the packaging layer and the Open XML SDK
/// report a broken package with many exception types, some of which a bug of ours would raise too; so the Word reader puts
/// only the library's own steps (open, follow a relationship, load a part) through <see cref="Step{T}"/>.
/// </summary>
internal static class PackageReading
{
    public static bool CannotRead(Exception exception) =>
        exception is OpenXmlPackageException or XmlException or InvalidDataException or IOException or NotSupportedException
            // FormatException covers a bad URI and a bad file format.
            or FormatException or ArgumentException or InvalidOperationException;

    public static T Step<T>(Func<T> libraryCall)
    {
        try
        {
            return libraryCall();
        }
        catch (Exception exception) when (CannotRead(exception))
        {
            throw new PackageUnreadableException(exception);
        }
    }
}
