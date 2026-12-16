using System.Net;
using System.Text.Json;

namespace CoreSuite.IntegrationTests;

/// <summary>The parts of a 403 problem response the tenant tests compare.</summary>
public sealed record ProblemBody(string? Reason, string? Detail);

public static class ProblemTestKit
{
    public static async Task<ProblemBody> ReadAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return new ProblemBody(
            body.RootElement.GetProperty("reason").GetString(),
            body.RootElement.GetProperty("detail").GetString());
    }

    /// <summary>Asserts a 403 and returns its <c>reason</c>.</summary>
    public static async Task<string?> ReasonAsync(HttpResponseMessage response) => (await ReadAsync(response)).Reason;

    /// <summary>The <c>reason</c> of a problem response, or null when the body has none (a bare 403 from authorization).</summary>
    public static async Task<string?> ReasonOrNullAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        using var body = JsonDocument.Parse(text);
        return body.RootElement.TryGetProperty("reason", out var reason) ? reason.GetString() : null;
    }
}
