using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace CoreSuite.SharedKernel;

/// <summary>
/// The public address of the application (<c>App:PublicUrl</c>), the one place that reads and trims it. Production always sets it
/// (checked at start-up); each caller names what it falls back to in development.
/// </summary>
public static class PublicUrl
{
    /// <summary>The configured address without a trailing slash; null when it is not set.</summary>
    public static string? Configured(IConfiguration configuration)
    {
        var publicUrl = configuration["App:PublicUrl"]?.TrimEnd('/');
        return string.IsNullOrWhiteSpace(publicUrl) ? null : publicUrl;
    }

    /// <summary>The configured address, else <paramref name="fallback"/>.</summary>
    public static string Or(IConfiguration configuration, string fallback) => Configured(configuration) ?? fallback;

    /// <summary>The configured address, else the origin of the request (right for local development, where the API serves the pages itself).</summary>
    public static string Or(IConfiguration configuration, HttpRequest request) => Or(configuration, $"{request.Scheme}://{request.Host}");
}
