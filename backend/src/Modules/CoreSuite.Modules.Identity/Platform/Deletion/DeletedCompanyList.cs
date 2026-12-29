using System.Text;
using System.Text.Json;

namespace CoreSuite.Modules.Identity.Platform.Deletion;

/// <summary>One line of the list outside the database: the proof of a deletion (ids, a reason and numbers, nothing that names a person).</summary>
public sealed record DeletionProof(
    Guid Id, string TenantId, TenantDeletionReason Reason, DateTimeOffset RequestedAt, Guid RequestedBy, DateTimeOffset DeletedAt,
    IReadOnlyDictionary<string, long> RowCounts, int FileCount);

/// <summary>The list cannot be read or written: nothing may be deleted until it can.</summary>
public sealed class DeletedCompanyListException(string message, Exception inner) : IOException(message, inner);

/// <summary>
/// The list of deleted companies in a volume of its own (slice 60): a restored database does not know what was deleted after its
/// backup, this file does. One JSON line per deletion, always written as a whole and renamed into place, so no half line exists.
/// </summary>
public sealed class DeletedCompanyList(string path) : IDisposable
{
    public const string Setting = "App:DeletionListPath";

    public const string DefaultPath = "deletions/deleted-companies.jsonl";

    // A line that lacks a field is unreadable, not a proof with zeros in it.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    private readonly SemaphoreSlim _gate = new(1, 1);

    public string Path { get; } = path;

    public void Dispose() => _gate.Dispose();

    public bool Exists => File.Exists(Path) || Directory.Exists(Path);

    /// <summary>Every line; empty when there is no file.</summary>
    public async Task<IReadOnlyList<DeletionProof>> ReadAsync(CancellationToken ct)
    {
        if (!Exists)
        {
            return [];
        }

        try
        {
            var lines = await File.ReadAllLinesAsync(Path, Encoding.UTF8, ct);
            return [.. lines.Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(line => JsonSerializer.Deserialize<DeletionProof>(line, Json) ?? throw new JsonException("An empty entry."))];
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            throw new DeletedCompanyListException("The list of deleted companies cannot be read.", exception);
        }
    }

    /// <summary>
    /// Reads the list and writes it again as a whole, which proves that both work. A missing file is made from
    /// <paramref name="proofs"/>, so the first start and a lost volume both work.
    /// </summary>
    public async Task<IReadOnlyList<DeletionProof>> PrepareAsync(Func<Task<IReadOnlyList<DeletionProof>>> proofs, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var lines = Exists ? await ReadAsync(ct) : await proofs();
            await WriteAsync(lines, ct);
            return lines;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Adds the line; nothing when its id is on the list already.</summary>
    public async Task AddAsync(DeletionProof proof, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var lines = await ReadAsync(ct);
            if (lines.All(line => line.Id != proof.Id))
            {
                await WriteAsync([.. lines, proof], ct);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task WriteAsync(IReadOnlyList<DeletionProof> lines, CancellationToken ct)
    {
        var temporary = Path + ".tmp";
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            var content = Encoding.UTF8.GetBytes(string.Concat(lines.Select(line => JsonSerializer.Serialize(line, Json) + "\n")));
            await using (var file = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await file.WriteAsync(content, ct);
                // On the disk before the rename: a power cut must not leave an empty list under the real name.
                file.Flush(flushToDisk: true);
            }

            File.Move(temporary, Path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new DeletedCompanyListException("The list of deleted companies cannot be written.", exception);
        }
    }
}
