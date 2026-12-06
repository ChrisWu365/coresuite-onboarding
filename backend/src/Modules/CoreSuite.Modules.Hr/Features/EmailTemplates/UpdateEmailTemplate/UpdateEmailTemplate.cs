using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.EmailTemplates.UpdateEmailTemplate;

/// <summary>The new wording and the version it was edited from.</summary>
/// <param name="Subject">One line, at most 200 characters; omitted (<c>null</c>) for the default layout, required for every other template.</param>
/// <param name="Body">1 to 10,000 characters.</param>
/// <param name="Version">The <c>version</c> of the template the edit started from; a newer stored version means 409.</param>
public sealed record UpdateEmailTemplateRequest(string? Subject, string Body, [property: JsonRequired] uint Version);

public sealed class UpdateEmailTemplateValidator : AbstractValidator<UpdateEmailTemplateRequest>
{
    public UpdateEmailTemplateValidator()
    {
        RuleFor(request => request.Subject).DraftSubject();
        RuleFor(request => request.Body).DraftBody();
    }
}

public sealed class UpdateEmailTemplateHandler(HrDbContext db, ICurrentUser currentUser)
{
    public async Task<Result<EmailTemplateResponse>> HandleAsync(string key, UpdateEmailTemplateRequest request, CancellationToken ct)
    {
        if (!EmailTemplateCatalog.TryParse(key, out var parsed))
        {
            return Result.Failure<EmailTemplateResponse>(EmailTemplateErrors.NotFound);
        }

        var actor = currentUser.RequireUserId();
        var editor = currentUser.RequireEmail();
        if (EmailTemplateDraft.Check(parsed, request.Subject, request.Body) is { } invalid)
        {
            return Result.Failure<EmailTemplateResponse>(invalid);
        }

        // Locked so two saves (or a save and a reset) run one after the other; the version check then decides on committed data.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockEmailTemplateAsync(parsed, ct) is not { } template)
        {
            return Result.Failure<EmailTemplateResponse>(EmailTemplateErrors.NotFound);
        }

        if (template.Version != request.Version)
        {
            return Result.Failure<EmailTemplateResponse>(EmailTemplateErrors.StaleVersion);
        }

        var now = DateTimeOffset.UtcNow;
        template.Update(request.Subject, request.Body, editor, now);
        db.AddEmailTemplateAction(template, EmailTemplateAuditActions.Updated, actor, now);
        await db.SaveChangesAsync(ct);
        // Not cancellable: once COMMIT is on its way, abandoning it would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(EmailTemplateResponse.From(template));
    }
}
