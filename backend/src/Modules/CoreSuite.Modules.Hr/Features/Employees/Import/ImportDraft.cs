namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>One row while the plan is built: its values, what is wrong with it and which site it means.</summary>
internal sealed class ImportDraft(ImportCandidateRow values, IEnumerable<ImportProblem> problems)
{
    private readonly List<ImportProblem> _problems = [.. problems];
    private ImportOutcome? _skipped;

    public ImportCandidateRow Values { get; } = values;

    public Guid? ExistingEmployeeId { get; private set; }

    /// <summary>The existing site of the row.</summary>
    public Guid? SiteId { get; set; }

    /// <summary>The key of the site the import would create (the database's idea of "the same name").</summary>
    public string? NewSiteKey { get; set; }

    public bool IsSkipped => _skipped is not null;

    public ImportOutcome Outcome => _skipped ?? (_problems.Any(problem => !problem.IsWarning) ? ImportOutcome.Error : ImportOutcome.Import);

    // In the order of the template's columns, whichever rule found them.
    public IReadOnlyList<ImportProblem> Problems => [.. _problems.OrderBy(problem => problem.Column)];

    /// <summary>A usable email address: without one the person cannot be looked up.</summary>
    public string? Email => Values.Email is { } email && !HasError(ImportColumn.Email) ? email : null;

    public bool HasError(ImportColumn column) => _problems.Any(problem => problem.Column == column && !problem.IsWarning);

    public void Error(ImportColumn column, string message) => _problems.Add(new ImportProblem(column, message, false));

    public void Warn(ImportColumn column, string message) => _problems.Add(new ImportProblem(column, message, true));

    /// <summary>A known person: the row is not checked further, so nothing already found is reported (AC-54.15).</summary>
    public void Skip(ImportOutcome outcome, Guid existingEmployeeId)
    {
        _skipped = outcome;
        ExistingEmployeeId = existingEmployeeId;
        _problems.Clear();
    }
}
