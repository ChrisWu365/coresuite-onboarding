namespace CoreSuite.SharedKernel;

/// <summary>The converter could not produce a PDF (unreachable, timed out, or it refused the file). The message holds no file content.</summary>
public sealed class PdfConversionException : Exception
{
    public PdfConversionException(string message)
        : base(message)
    {
    }

    public PdfConversionException(string message, Exception inner)
        : base(message, inner)
    {
    }
}

/// <summary>The only way the application turns a Word file into a PDF: an outside service (Gotenberg), never in process.</summary>
public interface IPdfConverter
{
    /// <summary>Converts a <c>.docx</c> to a PDF. Throws <see cref="PdfConversionException"/> when the converter fails.</summary>
    Task<byte[]> ConvertDocxToPdfAsync(byte[] docx, CancellationToken ct);
}
