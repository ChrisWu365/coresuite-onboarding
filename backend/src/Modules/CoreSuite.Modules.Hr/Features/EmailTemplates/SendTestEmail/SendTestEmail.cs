using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Features.EmailTemplates.SendTestEmail;

public sealed partial class SendTestEmailHandler(
    ICurrentUser currentUser, IEmailSender emailSender, TenantMail tenantMail, ILogger<SendTestEmailHandler> logger)
{
    public const string SubjectPrefix = "[Test] ";

    /// <summary>Counter label of every test email: a draft is not a real delivery kind.</summary>
    public const string TestKind = "TemplateTest";

    /// <summary>
    /// Sends the draft with sample data to the signed-in admin's own address only, never to anyone else, and saves nothing.
    /// </summary>
    public async Task<Result<TestEmailResponse>> HandleAsync(string key, EmailTemplateDraftRequest request, CancellationToken ct)
    {
        if (!EmailTemplateCatalog.TryParse(key, out var parsed))
        {
            return Result.Failure<TestEmailResponse>(EmailTemplateErrors.NotFound);
        }

        if (EmailTemplateDraft.Check(parsed, request.Subject, request.Body) is { } invalid)
        {
            return Result.Failure<TestEmailResponse>(invalid);
        }

        if (currentUser.Email is not { Length: > 0 } recipient)
        {
            return Result.Failure<TestEmailResponse>(EmailTemplateErrors.NoTestRecipient);
        }

        var templates = await tenantMail.LoadTemplatesAsync(ct);
        var rendered = templates.RenderDraft(parsed, request.Subject, request.Body);
        try
        {
            // The default layout has no subject of its own: the test email carries the template's name.
            var subject = SubjectPrefix + (rendered.Subject ?? EmailTemplateCatalog.Of(parsed).Name);
            await emailSender.SendAsync(TestKind, recipient, subject, rendered.Body, ct, identity: await tenantMail.IdentityAsync(ct));
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            // The address is not in the entry: a provider's error can repeat it, and it is encrypted at rest.
            LogNotSent(EmailFailures.LogDetails(exception));
            return Result.Failure<TestEmailResponse>(EmailTemplateErrors.TestEmailFailed(EmailFailures.ReasonOf(exception)));
        }

        return Result.Success(new TestEmailResponse(recipient));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "A template test email was not sent ({Failure}).")]
    private partial void LogNotSent(string failure);
}
