using System.Text.Json;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.UnitTests;

[Trait("AC", "AC-01.28")]
public class DomainExceptionHandlerTests
{
    private static async Task<(bool Handled, DefaultHttpContext Context, JsonElement Body)> HandleAsync(Exception exception)
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = new MemoryStream();
        var handler = new DomainExceptionHandler(services.GetRequiredService<IProblemDetailsService>());

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        context.Response.Body.Position = 0;
        var body = context.Response.Body.Length == 0
            ? default
            : await JsonSerializer.DeserializeAsync<JsonElement>(context.Response.Body);
        return (handled, context, body);
    }

    [Fact]
    public async Task A_domain_exception_is_409_under_errors_status()
    {
        var (handled, context, body) = await HandleAsync(new DomainException("Only an approved candidate can be converted."));

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status409Conflict, context.Response.StatusCode);
        Assert.Equal(409, body.GetProperty("status").GetInt32());
        Assert.Equal(
            "Only an approved candidate can be converted.",
            body.GetProperty("errors").GetProperty("status")[0].GetString());
    }

    [Fact]
    public async Task A_domain_exception_with_a_field_is_reported_under_it()
    {
        var error = new Error(ErrorKind.Validation, "x", "Too long.", "profile");

        var (_, _, body) = await HandleAsync(new DomainException(error));

        Assert.Equal("Too long.", body.GetProperty("errors").GetProperty("profile")[0].GetString());
    }

    [Fact]
    public async Task Any_other_exception_is_left_to_the_next_handler()
    {
        var (handled, context, _) = await HandleAsync(new InvalidOperationException("boom"));

        Assert.False(handled);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public void A_domain_exception_requires_an_error() =>
        Assert.Throws<ArgumentNullException>(() => new DomainException((Error)null!));
}
