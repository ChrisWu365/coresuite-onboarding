using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.Modules.Hr.Features.Employees.Import;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;

namespace CoreSuite.Modules.Hr.Features.Documents;

/// <summary>
/// The only way an uploaded Office file is parsed, and at most <see cref="MaxAtOnce"/> at a time in the whole process: one
/// file at the limits takes up to about 270 MB of the heap the API shares between all companies, so a few at once end it.
/// A singleton. A slot is held for the in-memory parsing only, never around the database, the file storage or the converter,
/// and no method here calls another that takes one: a holder therefore never waits for anything, so nothing can deadlock.
/// </summary>
/// <param name="wait">How long a request waits for a slot before it is answered 503.</param>
public sealed class OfficeParsing(TimeSpan wait) : IDisposable
{
    public const int MaxAtOnce = 2;

    private readonly SemaphoreSlim _slots = new(MaxAtOnce, MaxAtOnce);

    public void Dispose() => _slots.Dispose();

    /// <summary>Why the upload is not an acceptable Word document (package, then sample wording), or null when it is.</summary>
    internal Task<string?> DocxUploadProblemAsync(IFormFile file, bool rejectSample, CancellationToken ct) => RunAsync(
        () =>
        {
            using var content = file.OpenReadStream();
            if (DocxUploadRules.PackageProblem(content) is { } problem)
            {
                return problem;
            }

            if (!rejectSample)
            {
                return null;
            }

            using var again = file.OpenReadStream();
            return SampleDocument.IsMarked(again) ? SampleDocument.Refusal : null;
        },
        ct);

    /// <summary>The upload error of a template's merge tags, or null; <see cref="DocxUnreadableException"/> when it cannot be read.</summary>
    internal Task<Error?> CheckTagsAsync(Stream docx, CancellationToken ct) =>
        RunAsync(() => MergeTags.Check(DocxTemplate.ReadTokens(docx)), ct);

    internal Task<byte[]> MergeAsync(Stream docx, IReadOnlyDictionary<string, string> values, CancellationToken ct) =>
        RunAsync(() => DocxTemplate.Merge(docx, values), ct);

    internal Task<Result<ImportSheet>> ReadSheetAsync(byte[] content, CancellationToken ct) =>
        RunAsync(() => ImportSheet.Read(content), ct);

    internal async Task<T> RunAsync<T>(Func<T> parse, CancellationToken ct)
    {
        using var slot = await EnterAsync(ct);
        return parse();
    }

    /// <summary>Takes a slot until the result is disposed. For <see cref="RunAsync{T}"/> and tests.</summary>
    /// <exception cref="ServerBusyException">No slot came free in time.</exception>
    internal async Task<IDisposable> EnterAsync(CancellationToken ct) =>
        await _slots.WaitAsync(wait, ct) ? new Slot(_slots) : throw new ServerBusyException();

    private sealed class Slot(SemaphoreSlim slots) : IDisposable
    {
        private SemaphoreSlim? _slots = slots;

        public void Dispose() => Interlocked.Exchange(ref _slots, null)?.Release();
    }
}
