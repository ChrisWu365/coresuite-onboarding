using System.Net;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.UnitTests;

/// <summary>The Gotenberg adapter over a fake HTTP handler: the request it builds and how each failure is reported.</summary>
public class GotenbergPdfConverterTests
{
    private sealed class FakeHandler(HttpStatusCode status = HttpStatusCode.OK, byte[]? body = null, bool hang = false, bool unreachable = false) : HttpMessageHandler
    {
        public List<(HttpRequestMessage Request, string Body)> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls.Add((request, request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken)));
            if (unreachable)
            {
                throw new HttpRequestException("connection refused");
            }

            if (hang)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return new HttpResponseMessage(status) { Content = new ByteArrayContent(body ?? "%PDF-1.7 fake"u8.ToArray()) };
        }
    }

    private static ServiceProvider Build(FakeHandler handler, string? url = "http://gotenberg:3000", TimeSpan? timeout = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(url is null ? [] : new Dictionary<string, string?> { ["Gotenberg:Url"] = url }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        var builder = services.AddGotenbergPdfConverter(configuration).ConfigurePrimaryHttpMessageHandler(() => handler);
        if (timeout is not null)
        {
            builder.ConfigureHttpClient(client => client.Timeout = timeout.Value);
        }

        return services.BuildServiceProvider();
    }

    [Fact]
    [Trait("AC", "AC-12.17")]
    public async Task A_docx_is_posted_to_the_libreoffice_route_and_the_pdf_is_returned()
    {
        var handler = new FakeHandler(body: [1, 2, 3, 4]);
        using var provider = Build(handler);

        var pdf = await provider.GetRequiredService<IPdfConverter>().ConvertDocxToPdfAsync("docx bytes"u8.ToArray(), CancellationToken.None);

        Assert.Equal([1, 2, 3, 4], pdf);
        var (request, body) = Assert.Single(handler.Calls);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("http://gotenberg:3000/forms/libreoffice/convert", request.RequestUri!.ToString());
        Assert.Contains("name=files", body.Replace("\"", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("filename=template.docx", body.Replace("\"", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("docx bytes", body, StringComparison.Ordinal);
    }

    [Theory]
    [Trait("AC", "AC-12.10")]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task A_non_success_answer_is_a_conversion_failure_that_does_not_echo_the_body(HttpStatusCode status)
    {
        using var provider = Build(new FakeHandler(status, "secret document text"u8.ToArray()));

        var exception = await Assert.ThrowsAsync<PdfConversionException>(
            () => provider.GetRequiredService<IPdfConverter>().ConvertDocxToPdfAsync([1], CancellationToken.None));

        Assert.DoesNotContain("secret", exception.Message, StringComparison.Ordinal);
        Assert.Contains(((int)status).ToString(System.Globalization.CultureInfo.InvariantCulture), exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("AC", "AC-12.10")]
    public async Task A_converter_that_is_down_is_a_conversion_failure()
    {
        using var provider = Build(new FakeHandler(unreachable: true));

        await Assert.ThrowsAsync<PdfConversionException>(
            () => provider.GetRequiredService<IPdfConverter>().ConvertDocxToPdfAsync([1], CancellationToken.None));
    }

    [Fact]
    [Trait("AC", "AC-12.10")]
    public async Task A_converter_that_times_out_is_a_conversion_failure()
    {
        using var provider = Build(new FakeHandler(hang: true), timeout: TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAsync<PdfConversionException>(
            () => provider.GetRequiredService<IPdfConverter>().ConvertDocxToPdfAsync([1], CancellationToken.None));
    }

    [Fact]
    [Trait("AC", "AC-12.10")]
    public async Task A_caller_that_gives_up_is_not_reported_as_a_converter_failure()
    {
        using var provider = Build(new FakeHandler(hang: true));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.GetRequiredService<IPdfConverter>().ConvertDocxToPdfAsync([1], cancellation.Token));
    }

    [Fact]
    [Trait("AC", "AC-12.17")]
    public void The_address_is_read_when_the_converter_is_first_used_not_at_startup()
    {
        using var provider = Build(new FakeHandler(), url: null);

        // Building the provider (what the OpenAPI export does) works; using the converter without an address does not.
        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IPdfConverter>());
    }
}
