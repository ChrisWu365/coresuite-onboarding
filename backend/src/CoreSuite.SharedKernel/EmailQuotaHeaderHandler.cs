using System.Globalization;
using System.Runtime.CompilerServices;

namespace CoreSuite.SharedKernel;

/// <summary>Reads the daily quota header of the provider's successful answers. An error answer says nothing about the plan here.</summary>
internal sealed class EmailQuotaHeaderHandler(EmailQuota quota, TimeProvider clock) : DelegatingHandler
{
    private const string Header = "x-resend-daily-quota";

    /// <summary>
    /// Set by a sender before its request and marked here when the answer to that request carries a number. It flows with the
    /// request, so another request's answer never marks it.
    /// </summary>
    internal static AsyncLocal<StrongBox<bool>?> Numbered { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var requestedAt = clock.GetUtcNow();
        var response = await base.SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            var singleSend = request.RequestUri?.AbsolutePath.EndsWith("/emails", StringComparison.Ordinal) == true;
            var used = UsedToday(response);
            if (Numbered.Value is { } numbered)
            {
                numbered.Value = used is not null;
            }

            quota.Answered(used, requestedAt, singleSend);
        }

        return response;
    }

    private static int? UsedToday(HttpResponseMessage response) =>
        response.Headers.TryGetValues(Header, out var values)
        && int.TryParse(values.FirstOrDefault(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var used)
            ? used
            : null;
}
