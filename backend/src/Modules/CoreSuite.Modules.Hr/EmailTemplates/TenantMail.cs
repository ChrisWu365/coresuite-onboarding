using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.Modules.Hr.EmailTemplates;

/// <summary>
/// What an email to a company's candidates and employees needs from the company (slice 42, AC-34.19, AC-34.20): the templates with the
/// company's name filled in, and the sender identity (the name as display name, the reply-to address). The company is the one the
/// context is bound to; its name and address come from the tenant directory, the one reader of the Identity module's table. The
/// profile is read once per scope: one request or one outbox turn belongs to one company. Account emails (password, invitations)
/// never come here: they keep the platform's own sender.
/// </summary>
public sealed class TenantMail(HrDbContext db, ITenantDirectory directory)
{
    private TenantMailProfile? _profile;

    /// <summary>Who the email says it is from; pass it to every send of a company's email.</summary>
    public async Task<EmailSenderIdentity> IdentityAsync(CancellationToken ct)
    {
        var profile = await ProfileAsync(ct);
        return new EmailSenderIdentity(profile.Name, profile.ReplyTo);
    }

    /// <summary>The company's name, shown at the top of the pages its links open (AC-34.21).</summary>
    public async Task<string> CompanyNameAsync(CancellationToken ct) => (await ProfileAsync(ct)).Name;

    /// <summary>The stored templates, read once so a batch of emails does not query per email.</summary>
    internal async Task<EmailTemplateSet> LoadTemplatesAsync(CancellationToken ct) =>
        new(await db.EmailTemplates.AsNoTracking().ToDictionaryAsync(template => template.Key, ct), (await ProfileAsync(ct)).Name);

    /// <summary>Reads the templates and renders one email; a sender with many emails loads the set once instead.</summary>
    internal async Task<RenderedEmail> RenderAsync(EmailTemplateKey key, IReadOnlyDictionary<string, string> values, CancellationToken ct) =>
        (await LoadTemplatesAsync(ct)).Render(key, values);

    private async Task<TenantMailProfile> ProfileAsync(CancellationToken ct) =>
        _profile ??= await directory.GetMailProfileAsync(db.RequiredTenantId(), ct)
            ?? throw new InvalidOperationException("The company of this context is not known to the tenant directory.");
}
