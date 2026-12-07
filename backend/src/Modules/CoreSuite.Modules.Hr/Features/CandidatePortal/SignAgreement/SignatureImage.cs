using System.Buffers.Binary;
using System.IO.Compression;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.SignAgreement;

/// <summary>
/// Checks a drawn signature before anything is sealed. It must be a PNG a browser canvas produces (8-bit, not interlaced),
/// at most <see cref="MaxBytes"/> and <see cref="MaxSide"/> pixels a side, and it must not be blank.
/// </summary>
/// <remarks>
/// Blank means every pixel equals the first one (a transparent or single-colour canvas). That needs the pixels, so the
/// image is inflated and un-filtered here: byte counts alone cannot tell, because a browser's PNG encoder stores a blank
/// canvas in a few bytes but a drawn one only slightly more.
/// </remarks>
internal static class SignatureImage
{
    public const int MaxBytes = 500 * 1024;
    public const int MaxSide = 2000;

    private static readonly byte[] Magic = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public enum Check
    {
        Ok,
        NotPng,
        TooLarge,
        Blank,
    }

    /// <summary>Decodes the base64 text; null when it is not valid base64.</summary>
    public static byte[]? Decode(string base64)
    {
        // A data URL prefix is tolerated: that is what canvas.toDataURL() returns.
        var comma = base64.IndexOf(',', StringComparison.Ordinal);
        var text = base64.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma >= 0 ? base64[(comma + 1)..] : base64;
        var buffer = new byte[(text.Length / 4 * 3) + 3];
        return Convert.TryFromBase64String(text, buffer, out var written) ? buffer[..written] : null;
    }

    public static Check Validate(byte[] png)
    {
        if (png.Length > MaxBytes)
        {
            return Check.TooLarge;
        }

        if (!TryReadHeader(png, out var width, out var height, out var channels) || !TryReadPixels(png, width, height, channels, out var uniform))
        {
            return Check.NotPng;
        }

        return uniform ? Check.Blank : Check.Ok;
    }

    private static bool TryReadHeader(byte[] png, out int width, out int height, out int channels)
    {
        width = height = channels = 0;
        if (png.Length < 33 || !png.AsSpan(0, 8).SequenceEqual(Magic) || !png.AsSpan(12, 4).SequenceEqual("IHDR"u8))
        {
            return false;
        }

        width = (int)BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(16, 4));
        height = (int)BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(20, 4));
        var depth = png[24];
        var colorType = png[25];
        var interlace = png[28];
        channels = colorType switch { 0 => 1, 2 => 3, 4 => 2, 6 => 4, _ => 0 };
        return channels > 0 && depth == 8 && interlace == 0 && width is > 0 and <= MaxSide && height is > 0 and <= MaxSide;
    }

    private static bool TryReadPixels(byte[] png, int width, int height, int channels, out bool uniform)
    {
        uniform = false;
        var idat = new MemoryStream();
        for (var offset = 8; offset + 12 <= png.Length;)
        {
            var length = (int)BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(offset, 4));
            if (length < 0 || offset + 12 + length > png.Length)
            {
                return false;
            }

            if (png.AsSpan(offset + 4, 4).SequenceEqual("IDAT"u8))
            {
                idat.Write(png, offset + 8, length);
            }

            offset += 12 + length;
        }

        var stride = width * channels;
        var raw = new byte[height * (stride + 1)];
        try
        {
            idat.Position = 0;
            using var inflate = new ZLibStream(idat, CompressionMode.Decompress);
            inflate.ReadExactly(raw);
        }
        catch (Exception exception) when (exception is InvalidDataException or EndOfStreamException)
        {
            return false;
        }

        // A filter byte above 4 is not PNG: refuse it instead of reading it as "no filter".
        for (var y = 0; y < height; y++)
        {
            if (raw[y * (stride + 1)] > 4)
            {
                return false;
            }
        }

        uniform = Unfilter(raw, height, stride, channels);
        return true;
    }

    /// <summary>Reverses the PNG row filters in place (each row reads the already restored row above); true when every pixel equals the first.</summary>
    private static bool Unfilter(byte[] raw, int height, int stride, int bpp)
    {
        var uniform = true;
        for (var y = 0; y < height; y++)
        {
            var start = (y * (stride + 1)) + 1;
            var filter = raw[start - 1];
            for (var x = 0; x < stride; x++)
            {
                var left = x >= bpp ? raw[start + x - bpp] : 0;
                var up = y > 0 ? raw[start - (stride + 1) + x] : 0;
                var upLeft = y > 0 && x >= bpp ? raw[start - (stride + 1) + x - bpp] : 0;
                raw[start + x] += filter switch
                {
                    1 => (byte)left,
                    2 => (byte)up,
                    3 => (byte)((left + up) / 2),
                    4 => Paeth(left, up, upLeft),
                    _ => (byte)0,
                };
                // The first pixel is the reference: x < bpp of row 0 is its own value.
                uniform = uniform && (y == 0 && x < bpp || raw[start + x] == raw[1 + (x % bpp)]);
            }
        }

        return uniform;
    }

    private static byte Paeth(int left, int up, int upLeft)
    {
        var estimate = left + up - upLeft;
        var distLeft = Math.Abs(estimate - left);
        var distUp = Math.Abs(estimate - up);
        var distUpLeft = Math.Abs(estimate - upLeft);
        return (byte)(distLeft <= distUp && distLeft <= distUpLeft ? left : distUp <= distUpLeft ? up : upLeft);
    }
}
