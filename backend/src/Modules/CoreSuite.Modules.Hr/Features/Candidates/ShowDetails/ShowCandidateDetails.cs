using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.SensitiveViews;
using CoreSuite.Modules.Hr.SensitiveViews;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates.ShowDetails;

// The show handlers (slice 41). Each loads the record (unknown: 404, no entry), adds the log entry and saves it BEFORE building the
// answer, so when the entry cannot be saved the save throws and no value is returned (AC-41.11). The permission is the endpoint's.
internal static class CandidateViews
{
    public static Task<Candidate?> LoadAsync(HrDbContext db, Guid id, CancellationToken ct) =>
        db.Candidates.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);

    public static Task LogAsync(
        HrDbContext db, ICurrentUser user, Guid id, bool personal, bool health, bool pay, string item, SensitiveViewPurpose? purpose, CancellationToken ct) =>
        db.LogViewAsync(user, id, null, personal, health, pay, item, purpose, ct);
}

public sealed class ShowCandidatePersonalDetailsHandler(HrDbContext db, ICurrentUser user)
{
    public async Task<Result<CandidatePersonalDetailsResponse>> HandleAsync(Guid id, ShowCandidatePersonalDetailsRequest request, CancellationToken ct)
    {
        var candidate = await CandidateViews.LoadAsync(db, id, ct);
        if (candidate is null)
        {
            return Result.Failure<CandidatePersonalDetailsResponse>(CandidateErrors.NotFound);
        }

        // The signer evidence lives in its own rows; a candidate who has not signed has nothing to show and nothing is logged.
        SignerEvidenceValues? evidence = null;
        if (request.Part is CandidatePersonalPart.Signature)
        {
            evidence = await db.ContractSignatures.AsNoTracking().Where(row => row.CandidateId == id)
                .Select(row => new SignerEvidenceValues(row.IpAddress, row.UserAgent)).SingleOrDefaultAsync(ct);
        }
        else if (request.Part is CandidatePersonalPart.HsInduction)
        {
            evidence = await db.HsInductions.AsNoTracking().Where(row => row.CandidateId == id)
                .Select(row => new SignerEvidenceValues(row.IpAddress, row.UserAgent)).SingleOrDefaultAsync(ct);
        }

        if (request.Part is CandidatePersonalPart.Signature or CandidatePersonalPart.HsInduction && evidence is null)
        {
            return Result.Success(new CandidatePersonalDetailsResponse(null, null, null, null, null));
        }

        var (item, response) = request.Part switch
        {
            CandidatePersonalPart.Identity => (SensitiveViewItems.Identity,
                new CandidatePersonalDetailsResponse(new IdentityValues(candidate.DateOfBirth, candidate.Address), null, null, null, null)),
            CandidatePersonalPart.RightToWork => (SensitiveViewItems.RightToWork,
                new CandidatePersonalDetailsResponse(null, new RightToWorkValues(candidate.VisaExpiryDate), null, null, null)),
            CandidatePersonalPart.TaxAndBank => (SensitiveViewItems.TaxAndBank,
                new CandidatePersonalDetailsResponse(null, null, new TaxAndBankValues(
                    candidate.IrdNumber, candidate.TaxCode, candidate.KiwiSaverStatus, candidate.KiwiSaverRate, candidate.BankAccount), null, null)),
            CandidatePersonalPart.Signature => (SensitiveViewItems.Signature, new CandidatePersonalDetailsResponse(null, null, null, evidence, null)),
            _ => (SensitiveViewItems.HsInduction, new CandidatePersonalDetailsResponse(null, null, null, null, evidence)),
        };

        await CandidateViews.LogAsync(db, user, id, true, false, false, item, null, ct);
        return Result.Success(response);
    }
}

public sealed class ShowCandidateHealthDetailsHandler(HrDbContext db, ICurrentUser user)
{
    public async Task<Result<CandidateHealthDetailsResponse>> HandleAsync(Guid id, CancellationToken ct)
    {
        var candidate = await CandidateViews.LoadAsync(db, id, ct);
        if (candidate is null)
        {
            return Result.Failure<CandidateHealthDetailsResponse>(CandidateErrors.NotFound);
        }

        await CandidateViews.LogAsync(db, user, id, false, true, false, SensitiveViewItems.Health, null, ct);
        return Result.Success(new CandidateHealthDetailsResponse(HealthDetail.From(candidate.HealthDeclarations)));
    }
}

public sealed class ShowCandidatePayRateHandler(HrDbContext db, ICurrentUser user)
{
    public async Task<Result<CandidatePayRateResponse>> HandleAsync(Guid id, ShowPayRateRequest request, CancellationToken ct)
    {
        var candidate = await CandidateViews.LoadAsync(db, id, ct);
        if (candidate is null)
        {
            return Result.Failure<CandidatePayRateResponse>(CandidateErrors.NotFound);
        }

        var purpose = request.Purpose is PayRatePurpose.Approve ? SensitiveViewPurpose.Approve : (SensitiveViewPurpose?)null;
        await CandidateViews.LogAsync(db, user, id, false, false, true, SensitiveViewItems.PayRate, purpose, ct);
        return Result.Success(new CandidatePayRateResponse(candidate.PayRate));
    }
}
