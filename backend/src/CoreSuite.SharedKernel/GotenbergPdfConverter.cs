using System.Net.Http.Headers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CoreSuite.SharedKernel;

public static class GotenbergRegistration
{
    // The caller waits for the conversion, so a stuck converter must not hold the request for HttpClient's default 100 seconds.
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Registers <see cref="IPdfConverter"/> on a typed HttpClient; returns the builder so tests can swap the handler.
    /// <c>Gotenberg:Url</c> is read when the client is first created, not at startup: the build-time OpenAPI export has
    /// no configuration and never converts anything.
    /// </summary>
    public static IHttpClientBuilder AddGotenbergPdfConverter(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return services.AddHttpClient<IPdfConverter, GotenbergPdfConverter>(client =>
        {
            var url = configuration["Gotenberg:Url"]?.Trim();
            if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url, UriKind.Absolute, out var baseAddress))
            {
                throw new InvalidOperationException("Gotenberg:Url must be set to the address of the Gotenberg service.");
            }

            client.BaseAddress = baseAddress;
            client.Timeout = Timeout;
        });
    }
}

/// <summary>Converts through Gotenberg's LibreOffice route (<c>POST /forms/libreoffice/convert</c>, multipart <c>files</c>).</summary>
public sealed partial class GotenbergPdfConverter(HttpClient client, ILogger<GotenbergPdfConverter> logger) : IPdfConverter
{
    public const string Route = "forms/libreoffice/convert";

    public async Task<byte[]> ConvertDocxToPdfAsync(byte[] docx, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(docx);
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(docx);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.wordprocessingml.document");
        // Gotenberg picks the converter by the file extension.
        form.Add(file, "files", "template.docx");

        try
        {
            using var response = await client.PostAsync(Route, form, ct);
            if (!response.IsSuccessStatusCode)
            {
                // Only the status is kept: the body can quote the document.
                LogRejected((int)response.StatusCode);
                throw new PdfConversionException($"The PDF converter answered {(int)response.StatusCode}.");
            }

            return await response.Content.ReadAsByteArrayAsync(ct);
        }
        catch (HttpRequestException exception)
        {
            LogFailed(exception.GetType().Name);
            throw new PdfConversionException("The PDF converter is unreachable.", exception);
        }
        catch (TaskCanceledException exception) when (!ct.IsCancellationRequested)
        {
            // HttpClient's own timeout, not the caller giving up.
            LogFailed(exception.GetType().Name);
            throw new PdfConversionException("The PDF converter timed out.", exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The PDF converter refused the file with status {Status}.")]
    private partial void LogRejected(int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The PDF converter could not be reached ({ExceptionType}).")]
    private partial void LogFailed(string exceptionType);
}
