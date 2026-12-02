using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;

/// <summary>
/// What the candidate sees when opening the link: who the form is for, what they entered before, the reviewer's
/// note when changes were requested, and the documents they uploaded (metadata only).
/// </summary>
public sealed record CandidateFormResponse(
    string FullName,
    string PositionTitle,
    CandidateStatus Status,
    DateTimeOffset TokenExpiresAt,
    DateOnly? DateOfBirth,
    string? Phone,
    string? Address,
    string? EmergencyContactName,
    string? EmergencyContactPhone,
    string? EmergencyContactRelationship,
    string? ReviewNote,
    IReadOnlyList<DocumentResponse> Documents)
{
    internal static CandidateFormResponse From(Candidate candidate, IReadOnlyList<DocumentResponse> documents) => new(
        candidate.FullName,
        candidate.PositionTitle,
        candidate.Status,
        candidate.TokenExpiresAt,
        candidate.DateOfBirth,
        candidate.Phone,
        candidate.Address,
        candidate.EmergencyContactName,
        candidate.EmergencyContactPhone,
        candidate.EmergencyContactRelationship,
        candidate.ReviewNote,
        documents);
}

public sealed class GetCandidateFormHandler(HrDbContext db)
{
    public async Task<Result<CandidateFormResponse>> HandleAsync(string token, CancellationToken ct)
    {
        var candidate = await db.FindCandidateByTokenAsync(token, ct);
        if (PortalAccess.Denial(candidate, DateTimeOffset.UtcNow) is { } denial)
        {
            return Result.Failure<CandidateFormResponse>(denial);
        }

        // Documents are looked up by the id of the candidate the token resolved to, never by an id from the request.
        var documents = await db.ListCandidateDocumentsAsync(candidate!.Id, ct);
        return Result.Success(CandidateFormResponse.From(candidate, documents));
    }
}
