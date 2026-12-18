namespace CoreSuite.Api.Auth;

/// <summary>Absolute links for account emails, built on the public address of the application as the candidate links are.</summary>
public static class AccountLinks
{
    /// <summary>
    /// <c>App:PublicUrl</c> when set (always, in production, behind the reverse proxy); otherwise the origin of the request, which
    /// is right for local development, where the pages are served by the API itself.
    /// </summary>
    public static string Origin(HttpRequest request, IConfiguration configuration)
    {
        var publicUrl = configuration["App:PublicUrl"]?.TrimEnd('/');
        return string.IsNullOrWhiteSpace(publicUrl) ? $"{request.Scheme}://{request.Host}" : publicUrl;
    }
}
