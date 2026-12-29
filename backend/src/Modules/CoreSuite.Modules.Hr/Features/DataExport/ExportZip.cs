using System.Buffers;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.DataExport;

/// <summary>
/// The ZIP file, written straight to the reader: nothing is kept on disk or in memory, and only asynchronous writes are used
/// (the server refuses synchronous ones). Each entry is closed before the next one starts.
/// </summary>
internal sealed class ExportZip(ZipArchive archive)
{
    private const int FlushAt = 64 * 1024;

    private static readonly JsonWriterOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public async Task TextAsync(string name, string text, CancellationToken ct)
    {
        await using var entry = await archive.CreateEntry(name, CompressionLevel.Fastest).OpenAsync(ct);
        await entry.WriteAsync(Encoding.UTF8.GetBytes(text), ct);
    }

    public async Task<int> JsonAsync(ExportTable table, CancellationToken ct)
    {
        var rows = 0;
        var header = table.Spec.Header;
        await using var entry = await archive.CreateEntry($"data/json/{table.Spec.Name}.json", CompressionLevel.Fastest).OpenAsync(ct);
        var buffer = new ArrayBufferWriter<byte>();
        await using var writer = new Utf8JsonWriter(buffer, Json);
        writer.WriteStartArray();
        await foreach (var row in table.Rows(ct).WithCancellation(ct))
        {
            writer.WriteStartObject();
            for (var i = 0; i < header.Count; i++)
            {
                writer.WritePropertyName(header[i]);
                ExportValues.Write(writer, row[i]);
            }

            writer.WriteEndObject();
            rows++;
            if (buffer.WrittenCount + writer.BytesPending >= FlushAt)
            {
                await DrainAsync(writer, buffer, entry, ct);
            }
        }

        writer.WriteEndArray();
        await DrainAsync(writer, buffer, entry, ct);
        return rows;
    }

    public async Task<int> CsvAsync(ExportTable table, CancellationToken ct)
    {
        var rows = 0;
        await using var entry = await archive.CreateEntry($"data/csv/{table.Spec.Name}.csv", CompressionLevel.Fastest).OpenAsync(ct);
        await entry.WriteAsync(Encoding.UTF8.GetPreamble(), ct);
        var text = new StringBuilder().AppendJoin(',', table.Spec.Header).Append("\r\n");
        await foreach (var row in table.Rows(ct).WithCancellation(ct))
        {
            text.AppendJoin(',', row.Select(CsvCells.Cell)).Append("\r\n");
            rows++;
            if (text.Length >= FlushAt)
            {
                await entry.WriteAsync(Encoding.UTF8.GetBytes(text.ToString()), ct);
                text.Clear();
            }
        }

        await entry.WriteAsync(Encoding.UTF8.GetBytes(text.ToString()), ct);
        return rows;
    }

    /// <summary>Stored, not compressed: documents are compressed already. Returns the SHA-256 of what was written.</summary>
    public async Task<string> FileAsync(string name, Stream content, CancellationToken ct)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var entry = await archive.CreateEntry(name, CompressionLevel.NoCompression).OpenAsync(ct);
        var buffer = ArrayPool<byte>.Shared.Rent(FlushAt);
        try
        {
            int read;
            // In pieces, so the speed of the reader is measured while a large file goes out.
            while ((read = await content.ReadAsync(buffer.AsMemory(0, FlushAt), ct)) > 0)
            {
                hash.AppendData(buffer, 0, read);
                await entry.WriteAsync(buffer.AsMemory(0, read), ct);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private static async Task DrainAsync(Utf8JsonWriter writer, ArrayBufferWriter<byte> buffer, Stream entry, CancellationToken ct)
    {
        await writer.FlushAsync(ct);
        await entry.WriteAsync(buffer.WrittenMemory, ct);
        buffer.ResetWrittenCount();
    }
}
