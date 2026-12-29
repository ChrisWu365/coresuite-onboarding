using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>
/// What is already known about the people in the file. Emails are compared within the company; the first rule that fits decides:
/// current employee, open candidate, former employee, the same email twice in the file (AC-54.10 to AC-54.13).
/// </summary>
internal static class ImportPeople
{
    public static async Task ApplyAsync(HrDbContext db, IFieldProtector protector, IReadOnlyList<ImportDraft> drafts, CancellationToken ct)
    {
        var fingerprints = drafts.Where(draft => draft.Email is not null)
            .ToDictionary(draft => draft, draft => protector.FingerprintOf(draft.Email!));
        var known = await db.FindByFingerprintsAsync([.. fingerprints.Values.Distinct()], ct);

        List<ImportDraft> left = [];
        foreach (var (draft, fingerprint) in fingerprints)
        {
            if (known.Current.TryGetValue(fingerprint, out var current))
            {
                draft.Skip(ImportOutcome.AlreadyEmployed, current);
            }
            else if (known.OpenCandidates.Contains(fingerprint))
            {
                draft.Error(ImportColumn.Email, "This person is being onboarded: activate or close the candidate, or remove the row.");
            }
            else if (known.Former.TryGetValue(fingerprint, out var former))
            {
                draft.Skip(ImportOutcome.FormerEmployee, former);
            }
            else
            {
                left.Add(draft);
            }
        }

        ReportDuplicates(left);
        await WarnAboutNamesAsync(db, drafts, ct);
    }

    // Named one by one up to here: 500 rows with one email would otherwise make an answer of megabytes.
    private const int NamedRows = 10;

    private static void ReportDuplicates(IEnumerable<ImportDraft> drafts)
    {
        foreach (var same in drafts.GroupBy(draft => PersonEmails.Normalize(draft.Email!), StringComparer.Ordinal).Where(group => group.Count() > 1))
        {
            // One more than is named, and one more for the row itself, which is left out.
            var rows = same.Select(draft => draft.Values.RowNumber).Order().Take(NamedRows + 2).ToList();
            var count = same.Count() - 1;
            foreach (var draft in same)
            {
                draft.Error(ImportColumn.Email, DuplicateMessage([.. rows.Where(row => row != draft.Values.RowNumber).Take(NamedRows)], count));
            }
        }
    }

    private static string DuplicateMessage(List<int> named, int count) => (named.Count, count - named.Count) switch
    {
        (1, 0) => $"The same email is in row {named[0]}.",
        (_, 0) => $"The same email is in rows {string.Join(", ", named.Take(named.Count - 1))} and {named[^1]}.",
        (_, var more) => $"The same email is in rows {string.Join(", ", named)} and {more} more.",
    };

    // The same name with another email, among the employed or in another row, may be the same person (AC-54.14).
    private static async Task WarnAboutNamesAsync(HrDbContext db, IReadOnlyList<ImportDraft> drafts, CancellationToken ct)
    {
        var named = drafts.Where(draft => draft.Values.FullName is not null).ToList();
        var employed = await db.FindEmployedNamesAsync([.. named.Select(draft => draft.Values.FullName!).Distinct()], ct);
        // Each key is made once, and each name holds its different keys only: many rows may share one name.
        var keys = named.ToDictionary(draft => draft, EmailKey);
        var emailsByName = named.GroupBy(draft => draft.Values.FullName!, StringComparer.OrdinalIgnoreCase).ToDictionary(
            group => group.Key, group => group.Select(draft => keys[draft]).ToHashSet(StringComparer.Ordinal), StringComparer.OrdinalIgnoreCase);
        foreach (var draft in named.Where(draft => !draft.IsSkipped))
        {
            var name = draft.Values.FullName!;
            // Another email exists when the name has more than this row's own.
            if (employed.Contains(name) || emailsByName[name].Count > 1)
            {
                draft.Warn(ImportColumn.FullName, "Someone else has this name with another email: check that this may be the same person.");
            }
        }
    }

    private static string EmailKey(ImportDraft draft) => PersonEmails.Normalize(draft.Values.Email ?? string.Empty);
}
