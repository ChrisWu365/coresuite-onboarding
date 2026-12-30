using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Employees;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.Search.GlobalSearch;

public sealed class GlobalSearchHandler(HrDbContext db, ICurrentMember member, IFieldProtector protector)
{
    /// <summary>
    /// The first matches of every area the member may read, one statement each; nothing is read for another area. A member
    /// limited to sites gets their own people and sites from the database itself, so nothing is filtered by site here.
    /// The areas run one after another, because they share one context.
    /// </summary>
    public async Task<Result<SearchResponse>> HandleAsync(string? search, CancellationToken ct)
    {
        var text = search?.Trim() ?? string.Empty;
        if (ListSearch.Refusal(1, search) is { } refusal)
        {
            return Result.Failure<SearchResponse>(refusal);
        }

        if (text.Length < SearchErrors.MinLength)
        {
            return Result.Failure<SearchResponse>(SearchErrors.TooShort);
        }

        var employees = member.Has(PermissionKey.EmployeesRead) ? await EmployeesAsync(text, ct) : null;
        var candidates = member.Has(PermissionKey.CandidatesRead) ? await CandidatesAsync(text, ct) : null;
        var sites = member.Has(PermissionKey.SitesRead) ? await SitesAsync(text, ct) : null;
        var hsDocuments = member.Has(PermissionKey.HsRead) ? await HsDocumentsAsync(text, ct) : null;
        var templates = member.Has(PermissionKey.ContractTemplatesRead) ? await ContractTemplatesAsync(text, ct) : null;
        return Result.Success(new SearchResponse(employees, candidates, sites, hsDocuments, templates));
    }

    private Task<SearchGroup<EmployeeHit>> EmployeesAsync(string text, CancellationToken ct) =>
        db.Employees.AsNoTracking().Matching(text, protector).GroupAsync(
            text, nameof(Employee.FullName),
            employee => employee.LifecycleStatus == LifecycleStatus.Inactive,
            employee => new EmployeeHit(employee.Id, employee.FullName, employee.PositionTitle, employee.LifecycleStatus),
            ct, WholeEmail<Employee>(text));

    private Task<SearchGroup<CandidateHit>> CandidatesAsync(string text, CancellationToken ct) =>
        db.Candidates.AsNoTracking().Matching(text, protector).GroupAsync(
            text, nameof(Candidate.FullName),
            CandidateStages.IsFinished(),
            candidate => new CandidateHit(candidate.Id, candidate.FullName, candidate.PositionTitle, candidate.Status),
            ct, WholeEmail<Candidate>(text));

    private Task<SearchGroup<SiteHit>> SitesAsync(string text, CancellationToken ct)
    {
        var pattern = ListSearch.PatternOf(text);
        return db.Sites.AsNoTracking()
            .Where(site => EF.Functions.ILike(site.Name, pattern, ListSearch.Escape)
                || EF.Functions.ILike(site.Address, pattern, ListSearch.Escape))
            .GroupAsync(
                text, nameof(Hr.Sites.Site.Name),
                site => !site.IsActive,
                site => new SiteHit(site.Id, site.Name, site.Address, site.IsActive),
                ct);
    }

    private Task<SearchGroup<DocumentHit>> HsDocumentsAsync(string text, CancellationToken ct)
    {
        var pattern = ListSearch.PatternOf(text);
        return db.HsDocuments.AsNoTracking()
            .Where(document => EF.Functions.ILike(document.Title, pattern, ListSearch.Escape))
            .GroupAsync(
                text, nameof(Hr.HsDocuments.HsDocument.Title),
                document => !document.IsActive,
                document => new DocumentHit(document.Id, document.Title, document.IsActive),
                ct);
    }

    private Task<SearchGroup<DocumentHit>> ContractTemplatesAsync(string text, CancellationToken ct)
    {
        var pattern = ListSearch.PatternOf(text);
        return db.ContractTemplates.AsNoTracking()
            .Where(template => EF.Functions.ILike(template.Title, pattern, ListSearch.Escape))
            .GroupAsync(
                text, nameof(Hr.ContractTemplates.ContractTemplate.Title),
                template => !template.IsActive,
                template => new DocumentHit(template.Id, template.Title, template.IsActive),
                ct);
    }

    // A person found by their whole address ranks with the best name matches (AC-59.7); only the blind index is compared.
    private System.Linq.Expressions.Expression<Func<TPerson, bool>>? WholeEmail<TPerson>(string text)
    {
        if (!text.Contains('@'))
        {
            return null;
        }

        var fingerprint = protector.FingerprintOf(text);
        return person => EF.Property<string>(person!, PersonEmails.IndexColumn) == fingerprint;
    }
}
