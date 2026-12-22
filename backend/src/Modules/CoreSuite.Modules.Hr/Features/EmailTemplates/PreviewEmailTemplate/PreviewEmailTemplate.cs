using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.EmailTemplates.PreviewEmailTemplate;

public sealed class PreviewEmailTemplateHandler(TenantMail tenantMail)
{
    /// <summary>Renders the draft with sample data. Nothing is saved or sent.</summary>
    public async Task<Result<EmailTemplatePreviewResponse>> HandleAsync(string key, EmailTemplateDraftRequest request, CancellationToken ct)
    {
        if (!EmailTemplateCatalog.TryParse(key, out var parsed))
        {
            return Result.Failure<EmailTemplatePreviewResponse>(EmailTemplateErrors.NotFound);
        }

        if (EmailTemplateDraft.Check(parsed, request.Subject, request.Body) is { } invalid)
        {
            return Result.Failure<EmailTemplatePreviewResponse>(invalid);
        }

        var templates = await tenantMail.LoadTemplatesAsync(ct);
        return Result.Success(EmailTemplatePreviewResponse.From(templates.RenderDraft(parsed, request.Subject, request.Body)));
    }
}
