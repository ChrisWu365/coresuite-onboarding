using System.Net.Sockets;
using System.Runtime.CompilerServices;
using CoreSuite.Modules.Hr.Features.DataExport;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Mvc.Testing;
using static CoreSuite.IntegrationTests.DataExportKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The application over real Kestrel with storage, limits and hooks a download test controls.</summary>
internal static class DataExportHosts
{
    // One host for all tests that do not stop it: a new one repeats the start-up work of every company in the database. The
    // tests of a collection run one after another, so each sets its storage, limits and hooks and the next replaces them.
    private static readonly ConditionalWeakTable<ApiFactory, ExportHost> Shared = [];

    public static WebApplicationFactory<Program> ExportKestrel(this ApiFactory factory, FaultyStorage storage, ExportLimits limits, bool own = false)
    {
        var host = own ? new ExportHost(factory) : Shared.GetValue(factory, key => new ExportHost(key));
        return host.Use(storage, limits);
    }

    /// <summary>A reader with a small receive buffer, so that what it does not read waits at the server on every system.</summary>
    public static HttpClient SlowReader(this WebApplicationFactory<Program> app)
    {
        using var usual = app.CreateClient();
        var handler = new SocketsHttpHandler
        {
            ConnectCallback = async (context, ct) =>
            {
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true, ReceiveBufferSize = 16 * 1024 };
                await socket.ConnectAsync(context.DnsEndPoint, ct);
                return new NetworkStream(socket, ownsSocket: true);
            },
        };
        return new HttpClient(handler) { BaseAddress = usual.BaseAddress };
    }

    public static HttpRequestMessage FileRequest(PreparedExport prepared)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, FileUrl(prepared.Id));
        request.Headers.Add("Cookie", prepared.Cookie);
        return request;
    }

    public static async Task<string> ExportStatusAsync(this ApiFactory factory, Guid id) =>
        (await factory.OwnerStringsAsync($"SELECT status FROM hr.data_exports WHERE id = '{id}'")).Single();

    public static async Task WaitForExportAsync(this ApiFactory factory, Guid id, string status)
    {
        for (var i = 0; i < 300 && await factory.ExportStatusAsync(id) != status; i++)
        {
            await Task.Delay(100);
        }

        Assert.Equal(status, await factory.ExportStatusAsync(id));
    }

    /// <summary>Waits until a statement that starts like this waits for a lock.</summary>
    public static async Task WaitForLockWaitAsync(this ApiFactory factory, string statement)
    {
        for (var i = 0; i < 200; i++)
        {
            var waiting = await factory.OwnerStringsAsync(
                "SELECT pid::text FROM pg_stat_activity WHERE datname = current_database() AND pid <> pg_backend_pid() "
                + $"AND wait_event_type = 'Lock' AND query LIKE '%{statement}%'");
            if (waiting.Count > 0)
            {
                return;
            }

            await Task.Delay(50);
        }

        Assert.Fail($"No statement '{statement}' waits for a lock.");
    }

    // Small files without bytes on disk: any key reads as one byte. For an export whose directory is larger than the buffers.
    public static Task InsertDocumentsAsync(this ApiFactory factory, string tenantId, int count, string name = "large.pdf") =>
        factory.OwnerExecuteAsync(
            "INSERT INTO hr.documents (id, document_type_id, original_file_name, content_type, size_bytes, storage_key, created_at, "
            + $"created_by, updated_at, updated_by, tenant_id) SELECT gen_random_uuid(), 7, '{name}', 'application/pdf', 1, "
            + $"'fake/' || gen_random_uuid(), now(), 'test', now(), 'test', '{tenantId}' FROM generate_series(1, {count})");
}

/// <summary>Every file reads as one byte.</summary>
internal sealed class OneByteStorage : IFileStorageService
{
    public Task<string> UploadAsync(Stream content, string fileName, string contentType, CancellationToken ct) =>
        Task.FromResult($"fake/{Guid.NewGuid()}");

    public Task<Stream> GetStreamAsync(string storageKey, CancellationToken ct) => Task.FromResult<Stream>(new MemoryStream([1]));

    public Task DeleteAsync(string storageKey, CancellationToken ct) => Task.CompletedTask;
}

/// <summary>The end of a response that was cut off.</summary>
internal static class CutOff
{
    // The read ends with an error, never as a finished response, and what arrived opens in no ZIP reader.
    public static async Task AssertNotAZipAsync(Stream body)
    {
        var received = new MemoryStream();
        await Assert.ThrowsAnyAsync<Exception>(() => body.CopyToAsync(received));
        received.Position = 0;
        Assert.Throws<InvalidDataException>(() => new System.IO.Compression.ZipArchive(received, System.IO.Compression.ZipArchiveMode.Read).Entries.Count);
    }
}
