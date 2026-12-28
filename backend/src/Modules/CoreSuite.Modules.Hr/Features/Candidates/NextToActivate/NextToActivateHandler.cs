using CoreSuite.Modules.Hr.Candidates;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates.NextToActivate;

/// <summary>Who can be activated next (AC-48.11). It only reads: no date leaves the server and nothing is logged.</summary>
public sealed class NextToActivateHandler(HrDbContext db)
{
    public async Task<NextToActivateResponse> HandleAsync(CancellationToken ct)
    {
        var waiting = await db.LoadReadyForActivationAsync(ct);
        // The visa expiry is encrypted at rest, so it cannot be compared in SQL: the ready candidates (few) are read, which
        // decrypts them in memory.
        var candidates = await db.Candidates.AsNoTracking()
            .Where(candidate => candidate.Status == CandidateStatus.ReadyForActivation)
            .ToDictionaryAsync(candidate => candidate.Id, ct);
        var today = WorkCalendar.Today(DateTimeOffset.UtcNow);

        // A candidate who left the status between the two reads is neither ready nor expired.
        var stillReady = waiting.Where(row => candidates.ContainsKey(row.Id)).ToList();
        // Left out because activation refuses them for certain, and they would otherwise be next every time. An email that now
        // belongs to an employee is not: their page says why, and HR has to resolve it.
        var ready = stillReady.Where(row => !WorkRights.VisaExpiredOn(candidates[row.Id].VisaExpiryDate, today)).ToList();
        var next = ready.Count > 0 ? ready[0] : null;
        return new NextToActivateResponse(next?.Id, next?.FullName, ready.Count, stillReady.Count - ready.Count);
    }
}
