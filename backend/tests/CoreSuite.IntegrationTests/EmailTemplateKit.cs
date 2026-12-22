using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Features.EmailTemplates;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the email template tests. The database is shared, so a test that edits a template resets it in <c>finally</c>.</summary>
internal static class EmailTemplateKit
{
    public const string TemplatesUrl = "/api/admin/email-templates";

    /// <summary>Who an email of the default tenant says it is from: the company's name, no reply-to unless a test sets one (AC-34.19, AC-34.20).</summary>
    public static readonly CoreSuite.SharedKernel.EmailSenderIdentity DefaultCompany = new(CoreSuite.SharedKernel.DefaultTenant.Name, null);

    private const string Footer = "\n\nYou received this email because your onboarding has been started. If you did not expect it, please ignore it and do not use the link.";

    /// <summary>What the seeded Default layout stores after every email: the company's name is a placeholder (AC-20.1, AC-34.22).</summary>
    public const string StoredSignOff = "\n\nKind regards,\n{{CompanyName}}" + Footer;

    /// <summary>What an email of the default tenant ends with once the placeholder is filled from the tenant's name (AC-34.19).</summary>
    public const string SignOff = "\n\nKind regards,\nA Company" + Footer;

    /// <summary>What a preview or test email ends with: the placeholder takes its sample value (AC-34.22).</summary>
    public const string SampleSignOff = "\n\nKind regards,\nHarbour Crew" + Footer;

    public static string Url(EmailTemplateKey key, string? action = null) => $"{TemplatesUrl}/{key}{(action is null ? string.Empty : "/" + action)}";

    public static async Task<EmailTemplateResponse> GetOkAsync(HttpClient client, EmailTemplateKey key)
    {
        using var response = await client.GetAsync(Url(key));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EmailTemplateResponse>())!;
    }

    /// <summary>The members that identify what is stored; the response record itself compares its lists by reference.</summary>
    public static (string?, string, DateTimeOffset?, string?, uint) Snapshot(EmailTemplateResponse template) =>
        (template.Subject, template.Body, template.EditedAt, template.EditedByEmail, template.Version);

    public static Task<HttpResponseMessage> PutAsync(HttpClient client, EmailTemplateKey key, string? subject, string body, uint version) =>
        client.PutAsJsonAsync(Url(key), new { subject, body, version });

    /// <summary>Saves new wording from the current version and returns the saved template.</summary>
    public static async Task<EmailTemplateResponse> SaveOkAsync(HttpClient client, EmailTemplateKey key, string? subject, string body)
    {
        var current = await GetOkAsync(client, key);
        using var response = await PutAsync(client, key, subject, body, current.Version);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EmailTemplateResponse>())!;
    }

    public static Task<HttpResponseMessage> PreviewAsync(HttpClient client, EmailTemplateKey key, string? subject, string body) =>
        client.PostAsJsonAsync(Url(key, "preview"), new { subject, body });

    public static Task<HttpResponseMessage> TestEmailAsync(HttpClient client, EmailTemplateKey key, string? subject, string body) =>
        client.PostAsJsonAsync(Url(key, "test-email"), new { subject, body });

    public static Task<HttpResponseMessage> ResetAsync(HttpClient client, EmailTemplateKey key) => client.PostAsync(Url(key, "reset"), null);

    /// <summary>Puts every template back to its predefined wording, so the next test sees the emails the application ships with.</summary>
    public static async Task ResetAllAsync(HttpClient admin)
    {
        foreach (var key in Enum.GetValues<EmailTemplateKey>())
        {
            using var response = await ResetAsync(admin, key);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    public static Task<List<AuditLog>> TemplateAuditAsync(this ApiFactory factory, EmailTemplateKey key) =>
        factory.QueryAsync(async db =>
        {
            var id = await db.EmailTemplates.AsNoTracking().Where(template => template.Key == key).Select(template => template.Id).SingleAsync();
            return await db.AuditLogs.AsNoTracking().Where(log => log.EntityId == id).OrderBy(log => log.OccurredAt).ThenBy(log => log.Id).ToListAsync();
        });

    /// <summary>Asserts a 400 whose <c>errors</c> name <paramref name="field"/> with a message containing <paramref name="fragment"/>.</summary>
    public static async Task AssertFieldErrorAsync(HttpResponseMessage response, string field, string fragment)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        var message = Assert.Single(problem.GetProperty("errors").GetProperty(field).EnumerateArray()).GetString();
        Assert.Contains(fragment, message, StringComparison.Ordinal);
    }
}
