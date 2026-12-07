using System.Buffers.Binary;
using System.IO.Compression;

namespace CoreSuite.TestSupport;

/// <summary>Builds small PNG files for the signature tests; compiled into both test projects.</summary>
internal static class PngKit
{
    /// <summary>An 8-bit RGBA PNG: transparent, with a dark diagonal when <paramref name="stroke"/>; filter 0 or 1 per row so both are exercised.</summary>
    public static byte[] Png(int width, int height, bool stroke, byte? fill = null)
    {
        var raw = new byte[height * ((width * 4) + 1)];
        for (var y = 0; y < height; y++)
        {
            var row = y * ((width * 4) + 1);
            raw[row] = (byte)(y % 2);
            var pixels = new byte[width * 4];
            for (var x = 0; x < width; x++)
            {
                var on = stroke && x == Math.Min(width - 1, y * width / height);
                var value = on ? (byte)0x20 : fill ?? 0;
                pixels[x * 4] = pixels[(x * 4) + 1] = pixels[(x * 4) + 2] = on ? value : fill ?? 0;
                pixels[(x * 4) + 3] = on || fill is not null ? (byte)255 : (byte)0;
            }

            for (var i = 0; i < pixels.Length; i++)
            {
                var left = i >= 4 ? pixels[i - 4] : 0;
                raw[row + 1 + i] = (byte)(raw[row] == 1 ? pixels[i] - left : pixels[i]);
            }
        }

        using var data = new MemoryStream();
        using (var zlib = new ZLibStream(data, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(raw);
        }

        var header = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(0), (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), (uint)height);
        header[8] = 8;
        header[9] = 6;
        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Chunk(png, "IHDR", header);
        Chunk(png, "IDAT", data.ToArray());
        Chunk(png, "IEND", []);
        return png.ToArray();
    }

    /// <summary>A PNG with the given header fields and raw (filtered) scanline bytes, for the validator's refusals.</summary>
    public static byte[] Custom(int width, int height, byte depth, byte colorType, byte interlace, byte[] raw)
    {
        using var data = new MemoryStream();
        using (var zlib = new ZLibStream(data, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(raw);
        }

        var header = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(0), (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), (uint)height);
        header[8] = depth;
        header[9] = colorType;
        header[12] = interlace;
        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Chunk(png, "IHDR", header);
        Chunk(png, "IDAT", data.ToArray());
        Chunk(png, "IEND", []);
        return png.ToArray();
    }

    private static void Chunk(Stream stream, string type, byte[] data)
    {
        var length = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(length, (uint)data.Length);
        stream.Write(length);
        var body = System.Text.Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
        stream.Write(body);
        var crc = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, Crc32(body));
        stream.Write(crc);
    }

    private static uint Crc32(byte[] bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in bytes)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }
}
