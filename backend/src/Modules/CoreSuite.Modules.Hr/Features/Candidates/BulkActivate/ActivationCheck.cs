using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Candidates.BulkActivate;

/// <summary>What the check knows of one candidate.</summary>
public sealed record CheckedCandidate(Guid Id, string FullName, Error? Refusal, string EmailFingerprint, bool NeedsEmail);

/// <summary>Says what an activation would do, without saving or locking anything.</summary>
public static class ActivationCheck
{
    /// <summary>The first person by name who can be activated takes the address; a later one with it is left out.</summary>
    public static BulkActivationResult Decide(
        IReadOnlyList<CheckedCandidate> inNameOrder, IReadOnlySet<string> employed, IReadOnlyList<Guid> unknown)
    {
        HashSet<string> taken = new(StringComparer.Ordinal);
        List<BulkActivationPerson> people = [];
        var emails = 0;
        foreach (var candidate in inNameOrder)
        {
            var outcome = OutcomeOf(candidate, employed, taken);
            emails += outcome == ActivationOutcome.Done && candidate.NeedsEmail ? 1 : 0;
            people.Add(new BulkActivationPerson(candidate.Id, candidate.FullName, outcome));
        }

        people.AddRange(unknown.Select(id => new BulkActivationPerson(id, null, ActivationOutcome.NotFound)));
        return new BulkActivationResult(people.Count(person => person.Outcome == ActivationOutcome.Done), emails, people);
    }

    private static ActivationOutcome OutcomeOf(CheckedCandidate candidate, IReadOnlySet<string> employed, HashSet<string> taken)
    {
        if (candidate.Refusal is { } refusal)
        {
            return ActivationOutcomes.Of(refusal);
        }

        if (employed.Contains(candidate.EmailFingerprint))
        {
            return ActivationOutcome.EmailTaken;
        }

        return taken.Add(candidate.EmailFingerprint) ? ActivationOutcome.Done : ActivationOutcome.SameEmail;
    }

    /// <summary>Four reads, whatever the number of people.</summary>
    internal static async Task<BulkActivationResult> CheckActivationAsync(
        this HrDbContext db, Guid[] ids, IFieldProtector protector, CancellationToken ct)
    {
        // Entities, because the visa date is encrypted.
        var candidates = await db.Candidates.AsNoTracking()
            .Where(candidate => ids.Contains(candidate.Id))
            .OrderBy(candidate => EF.Functions.Collate(candidate.FullName, ListSearch.NameCollation)).ThenBy(candidate => candidate.Id)
            .ToListAsync(ct);
        var fingerprints = candidates.Select(candidate => protector.FingerprintOf(candidate.Email)).ToList();
        var employed = await db.EmployedWithFingerprints(fingerprints)
            .Select(employee => EF.Property<string>(employee, PersonEmails.IndexColumn))
            .ToListAsync(ct);
        var completed = await db.CompletedVersionsOfAsync(ids, ct);
        var mandatory = await db.HsDocuments.AsNoTracking().Where(HsDocument.IsActiveMandatory).ToListAsync(ct);

        var today = WorkCalendar.Today(DateTimeOffset.UtcNow);
        var checkedPeople = candidates.Select((candidate, index) => new CheckedCandidate(
            candidate.Id, candidate.FullName, candidate.ActivationRefusal(today), fingerprints[index],
            MandatoryHs.Missing(mandatory, completed[candidate.Id].ToHashSet()).Any())).ToList();
        var known = candidates.Select(candidate => candidate.Id).ToHashSet();
        return Decide(checkedPeople, employed.ToHashSet(StringComparer.Ordinal), [.. ids.Where(id => !known.Contains(id))]);
    }

    private static async Task<ILookup<Guid, (Guid, int)>> CompletedVersionsOfAsync(this HrDbContext db, Guid[] ids, CancellationToken ct)
    {
        var rows = await db.CandidateHsVersions.AsNoTracking()
            .Where(row => ids.Contains(row.CandidateId) && row.CompletedAt != null)
            .Join(db.HsDocumentVersions, row => row.HsDocumentVersionId, version => version.Id,
                (row, version) => new { row.CandidateId, version.HsDocumentId, version.Version })
            .ToListAsync(ct);
        return rows.ToLookup(row => row.CandidateId, row => (row.HsDocumentId, row.Version));
    }
}
