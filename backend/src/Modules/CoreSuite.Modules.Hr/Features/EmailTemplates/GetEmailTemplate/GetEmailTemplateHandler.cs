using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.Features.EmailTemplates.GetEmailTemplate;

public sealed class GetEmailTemplateHandler(HrDbContext db)
{
    public async Task<Result<EmailTemplateResponse>> HandleAsync(string key, CancellationToken ct)
    {
        if (!EmailTemplateCatalog.TryParse(key, out var parsed))
        {
            return Result.Failure<EmailTemplateResponse>(EmailTemplateErrors.NotFound);
        }

        var template = await db.EmailTemplates.AsNoTracking().SingleOrDefaultAsync(row => row.Key == parsed, ct);
        return template is null
            ? Result.Failure<EmailTemplateResponse>(EmailTemplateErrors.NotFound)
            : Result.Success(EmailTemplateResponse.From(template));
    }
}
