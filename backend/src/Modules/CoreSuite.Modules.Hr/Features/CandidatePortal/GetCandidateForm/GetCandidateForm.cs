using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.GetCandidateForm;

/// <summary>
/// What the candidate sees when opening the link: who the form is for, what they entered before, the reviewer's
/// note when changes were requested, the documents they uploaded (metadata only), what the wizard steps saved so
/// far, and which steps are complete (the wizard opens at the first one that is not).
/// <c>CompanyName</c> is the company that sent the link, shown at the top of the pages; empty when it is not known.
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
    IReadOnlyList<DocumentResponse> Documents,
    OnboardingDetails Onboarding,
    IReadOnlyList<OnboardingStep> CompletedSteps,
    string? CompanyName = null)
{
    internal static CandidateFormResponse From(Candidate candidate, IReadOnlyList<DocumentResponse> documents, DateTimeOffset now, string? companyName = null) => new(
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
        documents,
        OnboardingDetails.From(candidate, now),
        candidate.CompletedSteps(documents.HasRightToWorkDocument(), now),
        companyName);
}

public sealed class GetCandidateFormHandler(HrDbContext db, TenantMail tenantMail)
{
    public async Task<Result<CandidateFormResponse>> HandleAsync(string token, CancellationToken ct)
    {
        var candidate = await db.FindCandidateByTokenAsync(token, ct);
        var now = DateTimeOffset.UtcNow;
        if (PortalAccess.Denial(candidate, now) is { } denial)
        {
            return Result.Failure<CandidateFormResponse>(denial);
        }

        // Documents are looked up by the id of the candidate the token resolved to, never by an id from the request.
        var documents = await db.ListCandidateDocumentsAsync(candidate!.Id, ct);
        return Result.Success(CandidateFormResponse.From(candidate, documents, now, await tenantMail.CompanyNameAsync(ct)));
    }
}
