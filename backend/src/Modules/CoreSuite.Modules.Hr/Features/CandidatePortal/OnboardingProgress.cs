using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Documents;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal;

/// <summary>What the portal needs beyond the candidate row to judge completeness: whether the proof is uploaded.</summary>
internal static class OnboardingProgress
{
    public static bool HasRightToWorkDocument(this IEnumerable<DocumentResponse> documents) =>
        documents.Any(document => document.DocumentTypeId == DocumentTypeIds.RightToWork);

    public static Task<bool> HasRightToWorkDocumentAsync(this HrDbContext db, Guid candidateId, CancellationToken ct) =>
        db.Documents.AnyAsync(document => document.CandidateId == candidateId && document.DocumentTypeId == DocumentTypeIds.RightToWork, ct);
}
