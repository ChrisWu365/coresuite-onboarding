using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;

namespace CoreSuite.Modules.Hr.Features.DataExport;

/// <summary>Who may download which export; the security stamp ends it with a change of password or two-factor sign-in.</summary>
public sealed record ExportTicket(Guid UserId, string TenantId, Guid ExportId, string SecurityStamp);

/// <summary>
/// The one-time right to download, in a cookie only the file of this export receives (never in an address). Protected and
/// limited to 5 minutes by Data Protection; "once" is the state <c>Prepared</c> of the export.
/// </summary>
public sealed class ExportTickets(IDataProtectionProvider protection)
{
    public const string CookieName = "coresuite-export";

    private readonly ITimeLimitedDataProtector _protector = protection.CreateProtector("data-export-ticket").ToTimeLimitedDataProtector();

    public void Issue(HttpResponse response, ExportTicket ticket) => response.Cookies.Append(
        CookieName,
        _protector.Protect(JsonSerializer.Serialize(ticket), DataExports.DataExport.StartWindow),
        new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = $"/api/data-exports/{ticket.ExportId}/file",
            MaxAge = DataExports.DataExport.StartWindow,
        });

    /// <summary>The ticket of the request for <paramref name="exportId"/>; null when there is none or it is not good.</summary>
    public ExportTicket? Read(HttpRequest request, Guid exportId)
    {
        if (request.Cookies[CookieName] is not { } value)
        {
            return null;
        }

        try
        {
            var ticket = JsonSerializer.Deserialize<ExportTicket>(_protector.Unprotect(value));
            return ticket?.ExportId == exportId ? ticket : null;
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException or JsonException)
        {
            return null;
        }
    }
}
