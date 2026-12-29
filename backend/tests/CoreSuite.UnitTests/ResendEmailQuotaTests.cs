using System.Diagnostics.Metrics;
using System.Net;
using System.Text;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.UnitTests;

/// <summary>What the real <c>AddResendEmail</c> wiring learns about the daily limit from a fake provider.</summary>
public class ResendEmailQuotaTests
{
    private sealed class FakeHandler(HttpStatusCode status, string body, string? used = null) : HttpMessageHandler
    {
        /// <summary>What happens elsewhere while the request is on its way.</summary>
        public Action? Meanwhile { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Meanwhile?.Invoke();
            var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            if (used is not null)
            {
                response.Headers.Add("x-resend-daily-quota", used);
            }

            return Task.FromResult(response);
        }
    }

    private static readonly DateTimeOffset Noon = new(2027, 3, 1, 12, 0, 0, TimeSpan.Zero);

    private sealed class NoonClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Noon;
    }

    private static ServiceProvider Build(FakeHandler handler)
    {
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(new NoonClock());
        services.AddResendEmail(new ResendSettings("re_test_key_123", "hr@example.com")).ConfigurePrimaryHttpMessageHandler(() => handler);
        services.AddSingleton<EmailQuota>();
        return services.BuildServiceProvider();
    }

    private static Task SendAsync(ServiceProvider provider) => provider.GetRequiredService<IEmailSender>()
        .SendAsync("Test", "a@example.com", "Subject", "Body", CancellationToken.None);

    private static int Allowed(ServiceProvider provider) =>
        provider.GetRequiredService<EmailQuota>().LinkEmailsAllowed(Noon);

    private static string Success => $$"""{"id":"{{Guid.NewGuid()}}"}""";

    private static string Refusal(string name) => $$"""{"statusCode":429,"name":"{{name}}","message":"no"}""";

    [Theory]
    [InlineData("77", 3)]
    [InlineData(null, 100)]
    [Trait("AC", "AC-53.19")]
    public async Task A_successful_answer_tells_the_plan_by_its_header(string? used, int allowed)
    {
        using var provider = Build(new FakeHandler(HttpStatusCode.OK, Success, used));

        await SendAsync(provider);

        Assert.Equal(allowed, Allowed(provider));
    }

    [Fact]
    [Trait("AC", "AC-53.19")]
    public async Task A_batch_answer_without_the_header_does_not_prove_that_there_is_no_daily_limit()
    {
        using var provider = Build(new FakeHandler(HttpStatusCode.OK, $$"""{"data":[{{Success}}]}"""));

        await provider.GetRequiredService<IEmailSender>()
            .SendBatchAsync([new BatchEmail("Test", "a@example.com", "Subject", "Body")], CancellationToken.None);

        Assert.Equal(10, Allowed(provider));
    }

    [Fact]
    [Trait("AC", "AC-53.19")]
    public async Task A_batch_without_a_number_is_counted_when_another_answer_reports_while_it_is_on_its_way()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, $$"""{"data":[{{Success}}]}""");
        using var provider = Build(handler);
        handler.Meanwhile = () => provider.GetRequiredService<EmailQuota>().Answered(75, Noon);

        await provider.GetRequiredService<IEmailSender>()
            .SendBatchAsync([new BatchEmail("Test", "a@example.com", "Subject", "Body")], CancellationToken.None);

        Assert.Equal(4, Allowed(provider));
    }

    [Fact]
    [Trait("AC", "AC-53.19")]
    public async Task An_error_answer_without_the_header_leaves_the_plan_unknown()
    {
        using var provider = Build(new FakeHandler(HttpStatusCode.TooManyRequests, Refusal("rate_limit_exceeded")));

        var error = await Record.ExceptionAsync(() => SendAsync(provider));

        Assert.NotNull(error);
        Assert.IsNotType<EmailQuotaExceededException>(error);
        Assert.Equal(10, Allowed(provider));
    }

    [Theory]
    [InlineData("daily_quota_exceeded")]
    [InlineData("monthly_quota_exceeded")]
    [Trait("AC", "AC-53.20")]
    public async Task A_used_up_limit_is_its_own_error_and_counts_as_deferred(string name)
    {
        using var provider = Build(new FakeHandler(HttpStatusCode.TooManyRequests, Refusal(name)));
        var outcomes = new List<string>();
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, meters) =>
            {
                if (instrument.Meter.Name == MeteredEmailSender.MeterName)
                {
                    meters.EnableMeasurementEvents(instrument);
                }
            },
        };
        var kind = $"Quota-{Guid.NewGuid():N}";
        listener.SetMeasurementEventCallback<long>((_, value, tags, _) =>
        {
            if (value > 0 && tags.ToArray().Any(tag => Equals(tag.Value, kind)))
            {
                outcomes.Add((string)tags.ToArray().Single(tag => tag.Key == "outcome").Value!);
            }
        });
        listener.Start();

        await Assert.ThrowsAsync<EmailQuotaExceededException>(() => provider.GetRequiredService<IEmailSender>()
            .SendBatchAsync([new BatchEmail(kind, "a@example.com", "Subject", "Body")], CancellationToken.None));

        Assert.Equal(["deferred"], outcomes);
        Assert.True(provider.GetRequiredService<EmailQuota>().IsUsedUp(Noon));
    }
}
