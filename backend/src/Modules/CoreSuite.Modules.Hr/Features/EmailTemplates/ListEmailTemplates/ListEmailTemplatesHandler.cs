using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.EmailTemplates.ListEmailTemplates;

public sealed class ListEmailTemplatesHandler(HrDbContext db)
{
    /// <summary>All templates in a fixed order: the three emails, then the default layout.</summary>
    public async Task<IReadOnlyList<EmailTemplateResponse>> HandleAsync(CancellationToken ct)
    {
        var templates = await db.EmailTemplates.AsNoTracking().ToListAsync(ct);
        return [.. templates.OrderBy(template => template.Key).Select(EmailTemplateResponse.From)];
    }
}
