using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.EmailTemplates.ResetEmailTemplate;

public sealed class ResetEmailTemplateHandler(HrDbContext db, ICurrentUser currentUser)
{
    /// <summary>Restores the predefined wording. A template that is already predefined is returned as it is, with no audit row.</summary>
    public async Task<Result<EmailTemplateResponse>> HandleAsync(string key, CancellationToken ct)
    {
        if (!EmailTemplateCatalog.TryParse(key, out var parsed))
        {
            return Result.Failure<EmailTemplateResponse>(EmailTemplateErrors.NotFound);
        }

        var actor = currentUser.RequireUserId();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockEmailTemplateAsync(parsed, ct) is not { } template)
        {
            return Result.Failure<EmailTemplateResponse>(EmailTemplateErrors.NotFound);
        }

        if (!template.IsPredefined)
        {
            template.Reset();
            db.AddEmailTemplateAction(template, EmailTemplateAuditActions.Reset, actor, DateTimeOffset.UtcNow);
            await db.SaveChangesAsync(ct);
        }

        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(EmailTemplateResponse.From(template));
    }
}
