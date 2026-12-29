namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>A site to create: the spelling of the first row that names it, and how many people it gets.</summary>
internal sealed record PlannedSite(string Key, string Name, int People);

/// <summary>What importing a file would do. The preview shows it; the import builds it again and saves it.</summary>
internal sealed record ImportPlan(IReadOnlyList<ImportDraft> Rows, IReadOnlyList<string> IgnoredColumns)
{
    private static readonly (ImportColumn Column, Func<ImportCandidateRow, bool> Filled)[] Personal =
    [
        (ImportColumn.Phone, row => row.Phone is not null),
        (ImportColumn.DateOfBirth, row => row.DateOfBirth is not null),
        (ImportColumn.Address, row => row.Address is not null),
        (ImportColumn.EmergencyContactName, row => row.EmergencyContactName is not null),
        (ImportColumn.EmergencyContactPhone, row => row.EmergencyContactPhone is not null),
        (ImportColumn.EmergencyContactRelationship, row => row.EmergencyContactRelationship is not null),
    ];

    public IEnumerable<ImportDraft> ToImport => Rows.Where(row => row.Outcome == ImportOutcome.Import);

    public int Skipped => Rows.Count(row => row.IsSkipped);

    public int WithErrors => Rows.Count(row => row.Outcome == ImportOutcome.Error);

    public IReadOnlyList<PlannedSite> NewSites =>
    [
        .. ToImport.Where(row => row.NewSiteKey is not null)
            .GroupBy(row => row.NewSiteKey!, StringComparer.Ordinal)
            .Select(group => new PlannedSite(group.Key, group.First().Values.SiteName!, group.Count())),
    ];

    public EmployeeImportPreview Preview(byte[] content, DateOnly today)
    {
        var rows = Rows.Select(View).ToList();
        var siteKeys = Rows.Select(row => row.SiteId?.ToString() ?? row.NewSiteKey).ToList();
        var importing = ToImport.Select(row => row.Values).ToList();
        return new EmployeeImportPreview(
            ImportHash.Of(content, today, rows, siteKeys),
            importing.Count,
            Skipped,
            WithErrors,
            rows,
            [.. NewSites.Select(site => new ImportNewSite(site.Name, site.People))],
            IgnoredColumns,
            [.. Personal.Select(column => new ImportFilledColumn(column.Column, importing.Count(column.Filled))).Where(column => column.Rows > 0)]);
    }

    private static EmployeeImportRow View(ImportDraft draft)
    {
        var row = draft.Values;
        return new EmployeeImportRow(
            row.RowNumber, row.FullName, row.Email, row.PositionTitle, row.StartDate, row.SiteName, row.SiteStartDate,
            draft.Outcome, draft.ExistingEmployeeId, draft.Problems);
    }
}
