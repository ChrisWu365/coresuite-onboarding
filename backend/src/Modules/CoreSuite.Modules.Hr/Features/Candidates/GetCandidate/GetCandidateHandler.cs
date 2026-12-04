using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.Candidates.GetCandidate;

public sealed class GetCandidateHandler(HrDbContext db)
{
    /// <summary>The candidate with its full history, oldest entry first, and the metadata of its documents.</summary>
    public Task<Result<CandidateDetail>> HandleAsync(Guid id, CancellationToken ct) => db.LoadCandidateDetailAsync(id, ct);
}
