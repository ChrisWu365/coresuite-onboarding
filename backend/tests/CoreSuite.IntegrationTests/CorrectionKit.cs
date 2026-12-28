using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Hr.Features.Employees;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.EmployeeOffboardingKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the slice 46 tests: close, correct, request changes, cancel and change an offboarding.</summary>
internal static partial class CorrectionKit
{
    [GeneratedRegex("/onboard/([A-Za-z0-9_-]+)")]
    private static partial Regex LinkInBody();

    public static string CancelUrl(Guid id) => $"{OffboardingUrl(id)}/cancel";

    public static Task<HttpResponseMessage> CloseAsync(HttpClient client, Guid id, string reason = "Position filled.") =>
        client.PostAsJsonAsync($"{CandidatesUrl}/{id}/close", new { reason });

    /// <summary>The close request with any of its fields, as a signed candidate needs.</summary>
    public static Task<HttpResponseMessage> CloseWithAsync(HttpClient client, Guid id, object body) =>
        client.PostAsJsonAsync($"{CandidatesUrl}/{id}/close", body);

    public static Task<HttpResponseMessage> CorrectAsync(HttpClient client, Guid id, object body) =>
        client.PutAsJsonAsync($"{CandidatesUrl}/{id}/invitation", body);

    /// <summary>A correction that changes nothing for a candidate made by <c>CreateAsync</c>, with the given replacements.</summary>
    public static Dictionary<string, object?> Correction(CandidateSummary candidate, params (string Field, object? Value)[] changes)
    {
        var body = new Dictionary<string, object?>
        {
            ["fullName"] = candidate.FullName,
            ["email"] = candidate.Email,
            ["positionTitle"] = candidate.PositionTitle,
        };
        foreach (var (field, value) in changes)
        {
            body[field] = value;
        }

        return body;
    }

    public static async Task<CorrectInvitationResponse> CorrectOkAsync(HttpClient client, Guid id, object body)
    {
        using var response = await CorrectAsync(client, id, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CorrectInvitationResponse>())!;
    }

    public static async Task<EmployeeDetail> OkDetailAsync(Task<HttpResponseMessage> send)
    {
        using var response = await send;
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EmployeeDetail>())!;
    }

    public static Task<HttpResponseMessage> CancelAsync(HttpClient client, Guid id) => client.PostAsync(CancelUrl(id), null);

    public static Task<HttpResponseMessage> ChangeLastDayAsync(HttpClient client, Guid id, string date) =>
        client.PutAsJsonAsync(OffboardingUrl(id), new { offboardingDate = date });

    /// <summary>The tokens of the links emailed to <paramref name="email"/>, oldest first.</summary>
    public static List<string> EmailedTokens(this ApiFactory factory, string email) =>
        [.. factory.EmailSender.Sent.Where(message => message.To == email).Select(message => LinkInBody().Match(message.Body).Groups[1].Value)];
}
