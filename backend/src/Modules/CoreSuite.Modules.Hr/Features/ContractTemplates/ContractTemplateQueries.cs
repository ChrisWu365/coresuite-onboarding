using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.ContractTemplates;

internal static class ContractTemplateQueries
{
    /// <summary>Every template, the one changed last first.</summary>
    public static async Task<IReadOnlyList<ContractTemplateResponse>> ListContractTemplatesAsync(this HrDbContext db, CancellationToken ct) =>
        await (from template in db.ContractTemplates.AsNoTracking()
               join version in db.ContractTemplateVersions.AsNoTracking()
                   on new { template.Id, Version = template.CurrentVersion } equals new { Id = version.ContractTemplateId, version.Version }
               orderby template.UpdatedAt descending, template.Id descending
               select new ContractTemplateResponse(
                   template.Id, template.Title, template.IsActive, template.CurrentVersion, version.PublishedAt, template.UpdatedAt))
            .ToListAsync(ct);

    public static async Task<ContractTemplateDetailResponse?> GetContractTemplateDetailAsync(this HrDbContext db, Guid id, CancellationToken ct)
    {
        var template = await db.ContractTemplates.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (template is null)
        {
            return null;
        }

        var versions = await (from version in db.ContractTemplateVersions.AsNoTracking()
                              where version.ContractTemplateId == id
                              join document in db.Documents.AsNoTracking() on version.DocumentId equals document.Id
                              orderby version.Version descending
                              select new ContractTemplateVersionResponse(
                                  version.Version, document.OriginalFileName, version.DocumentId, version.PublishedAt, version.PublishedBy,
                                  version.Version == template.CurrentVersion))
            .ToListAsync(ct);
        var latest = versions.Single(version => version.IsLatest);
        return new ContractTemplateDetailResponse(ContractTemplateResponse.From(template, latest.PublishedAt), versions);
    }
}
