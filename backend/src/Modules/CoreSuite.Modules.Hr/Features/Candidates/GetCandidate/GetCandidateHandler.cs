using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.Candidates.GetCandidate;

public sealed class GetCandidateHandler(HrDbContext db, ICurrentMember member)
{
    /// <summary>The candidate with its full history, oldest entry first, and the metadata of its documents; the groups the caller may not read are withheld.</summary>
    public Task<Result<CandidateDetail>> HandleAsync(Guid id, CancellationToken ct) => db.LoadCandidateDetailAsync(id, DetailAccess.Of(member), ct);
}
