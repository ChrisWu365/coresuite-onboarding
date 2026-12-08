using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.Modules.Hr.Features.Employees;
using CoreSuite.Modules.Hr.Features.HsDocuments.RegenerateHsLink;
using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the email outbox and H&amp;S link tests.</summary>
internal static partial class OutboxKit
{
    public static string LinkUrl(Guid employeeId) => $"/api/admin/employees/{employeeId}/hs-link";

    public static string EmailUrl(Guid employeeId) => $"{LinkUrl(employeeId)}/email";

    public static Task<List<EmailOutboxItem>> JobsOfAsync(this ApiFactory factory, Guid employeeId) =>
        factory.QueryAsync(db => db.EmailOutbox.AsNoTracking().Where(job => job.EmployeeId == employeeId)
            .OrderBy(job => job.CreatedAt).ThenBy(job => job.Id).ToListAsync());

    public static Task<EmailOutboxItem> JobAsync(this ApiFactory factory, Guid id) =>
        factory.QueryAsync(db => db.EmailOutbox.AsNoTracking().SingleAsync(job => job.Id == id));

    public static Task<HsLink?> HsLinkOfAsync(this ApiFactory factory, Guid employeeId) =>
        factory.QueryAsync(db => db.HsLinks.AsNoTracking().SingleOrDefaultAsync(link => link.EmployeeId == employeeId));

    /// <summary>One processor run as the background sender would make it; returns how many jobs it handled.</summary>
    public static async Task<int> ProcessAsync(this ApiFactory factory, DateTimeOffset? now = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<EmailOutboxProcessor>()
            .ProcessDueAsync(now ?? DateTimeOffset.UtcNow, CancellationToken.None);
    }

    /// <summary>
    /// Handles every job that is due, so a test sees only its own: the database is shared and earlier tests
    /// leave their link jobs pending (the worker is off).
    /// </summary>
    public static async Task DrainOutboxAsync(this ApiFactory factory, DateTimeOffset? now = null)
    {
        while (await factory.ProcessAsync(now) > 0)
        {
        }
    }

    public static IEnumerable<SentEmail> SentTo(this ApiFactory factory, string email) =>
        factory.EmailSender.Sent.Where(mail => mail.To == email);

    /// <summary>The token in the link of an email body.</summary>
    public static string TokenIn(string body) => TokenPattern().Match(body).Groups[1].Value;

    public static async Task SetEmailAsync(HttpClient admin, Guid employeeId, string email)
    {
        var update = ValidUpdate();
        update["email"] = email;
        using var response = await PutAsync(admin, employeeId, update);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public static async Task<EmployeeResponse> NewUndeliverableEmployeeAsync(this ApiFactory factory, HttpClient admin)
    {
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        await SetEmailAsync(admin, employee.Id, $"{RecordingEmailSender.FailingRecipientMarker}-{Guid.NewGuid():N}@example.com");
        return employee with { Email = (await GetDetailAsync(admin, employee.Id)).Email };
    }

    public static async Task<HsLinkResponse> RegenerateOkAsync(HttpClient admin, Guid employeeId)
    {
        using var response = await admin.PostAsync(LinkUrl(employeeId), null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<HsLinkResponse>())!;
    }

    public static string HashOfUrl(string url) => CandidateToken.Hash(url[(url.LastIndexOf('/') + 1)..]);

    [GeneratedRegex(@"/hs/([A-Za-z0-9_-]+)")]
    private static partial Regex TokenPattern();
}
