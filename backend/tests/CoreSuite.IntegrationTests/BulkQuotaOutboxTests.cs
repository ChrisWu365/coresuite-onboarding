using System.Net;
using System.Text;
using System.Text.Json;
using CoreSuite.Modules.Hr.Outbox;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static CoreSuite.IntegrationTests.BulkKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The outbox against a provider with a daily limit: a host of its own with the real sender and a fake Resend.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class BulkQuotaOutboxTests(ApiFactory factory)
{
    // The day of the test host: noon of tomorrow, so that every job queued now is due and no test depends on the hour it runs at.
    private static readonly TimeSpan StartOfDay = new(12, 0, 0);

    private sealed class HostClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(DateTime.UtcNow.Date.AddDays(1) + StartOfDay, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly HostClock _clock = new();

    /// <summary>Answers single sends and batches; counts the day as the real header does.</summary>
    private sealed class FakeResend : HttpMessageHandler
    {
        public int Used { get; set; }

        public bool RefuseBatches { get; init; }

        public List<int> Batches { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var batch = request.RequestUri!.AbsolutePath.EndsWith("/batch", StringComparison.Ordinal);
            if (batch && RefuseBatches)
            {
                return Json(HttpStatusCode.TooManyRequests, """{"statusCode":429,"name":"daily_quota_exceeded","message":"no"}""");
            }

            var count = 1;
            if (batch)
            {
                using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
                count = body.RootElement.GetArrayLength();
                Batches.Add(count);
            }

            Used += count;
            var ids = string.Join(',', Enumerable.Range(0, count).Select(_ => $$"""{"id":"{{Guid.NewGuid()}}"}"""));
            var response = Json(HttpStatusCode.OK, batch ? $$"""{"data":[{{ids}}]}""" : ids);
            response.Headers.Add("x-resend-daily-quota", Used.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return response;
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
            new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }

    // Scope validation off, as in Production: the Resend SDK reads its options as a scoped service behind the singleton sender.
    private WebApplicationFactory<Program> Host(FakeResend resend, EmailQuota quota) => factory.WithWebHostBuilder(builder =>
        builder.UseDefaultServiceProvider(options => options.ValidateScopes = false).ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddResendEmail(new ResendSettings("re_test_key_123", "hr@example.com")).ConfigurePrimaryHttpMessageHandler(() => resend);
            services.RemoveAll<EmailQuota>();
            services.AddSingleton(quota);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(_clock);
        }));

    // The day's allowance is shared, so no job of another test may be queued here, also not one whose back-off ends meanwhile.
    private Task<int> EmptyOutboxAsync() => factory.OwnerQueryAsync(db => db.Database.ExecuteSqlRawAsync("DELETE FROM hr.email_outbox"));

    private void Report(EmailQuota quota, int used) => quota.Answered(used, _clock.Now);

    private Task<int> RunAsync(WebApplicationFactory<Program> host) =>
        host.Services.GetRequiredService<EmailOutboxTurns>().RunAsync(_clock.Now, CancellationToken.None);

    private async Task<Guid[]> QueueAsync(BulkCompany company, int count)
    {
        var ids = await factory.PeopleAsync([.. Enumerable.Range(0, count).Select(index => new Person($"Quota {index:D2}"))]);
        await company.Admin.BulkOkAsync(LinksUrl, LinksBody(ids, false));
        return ids;
    }

    private Task<int> CountAsync(Guid[] ids, EmailOutboxStatus status) => factory.QueryAsync(db => db.EmailOutbox.CountAsync(
        job => ids.Contains(job.EmployeeId!.Value) && job.Status == status && (status == EmailOutboxStatus.Sent || job.Attempts == 0)));

    [Fact]
    [Trait("AC", "AC-53.19")]
    public async Task Two_companies_share_the_day_and_link_emails_stop_at_80()
    {
        await EmptyOutboxAsync();
        using var first = await factory.CompanyAsync();
        using var firstScope = first.Enter();
        var one = await QueueAsync(first, 12);
        using var second = await factory.CompanyAsync();
        using var secondScope = second.Enter();
        var two = await QueueAsync(second, 12);
        var resend = new FakeResend { Used = 65 };
        var quota = new EmailQuota();
        Report(quota, 65);
        using var host = Host(resend, quota);

        var handled = await RunAsync(host);

        Assert.Equal(15, handled);
        Assert.Equal([10, 5], resend.Batches);
        int[] sent = [await SentAsync(first, one), await SentAsync(second, two)];
        Assert.Equal(15, sent.Sum());
        Assert.Contains(10, sent);
        Assert.Contains(5, sent);
        // The day is used up to the reserve: nothing more goes.
        Assert.Equal(0, await RunAsync(host));
        await factory.DrainOutboxAsync();
    }

    private async Task<int> SentAsync(BulkCompany company, Guid[] ids)
    {
        using var scope = company.Enter();
        return await CountAsync(ids, EmailOutboxStatus.Sent);
    }

    [Fact]
    [Trait("AC", "AC-53.20")]
    public async Task A_refusal_keeps_the_candidate_email_that_went_first_and_counts_no_attempt()
    {
        await EmptyOutboxAsync();
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var people = await factory.PeopleAsync(new Person("Refused One"), new Person("Refused Two"));
        await admin.BulkOkAsync(LinksUrl, LinksBody(people, false));
        var (candidate, token) = await factory.ContractSignedAsync(admin);
        (await factory.SignInductionOkAsync(token, candidate)).Dispose();
        var quota = new EmailQuota();
        quota.AssumeNoDailyLimit();
        using var host = Host(new FakeResend { RefuseBatches = true }, quota);

        var handled = await RunAsync(host);

        Assert.Equal(1, handled);
        var completion = await factory.QueryAsync(db => db.EmailOutbox.AsNoTracking().SingleAsync(job => job.CandidateId == candidate));
        Assert.Equal(EmailOutboxStatus.Sent, completion.Status);
        Assert.Equal(2, await CountAsync(people, EmailOutboxStatus.Pending));
        Assert.Equal(0, await RunAsync(host));
        await factory.DrainOutboxAsync();
    }

    [Fact]
    [Trait("AC", "AC-53.19")]
    public async Task A_candidate_email_goes_when_link_emails_have_used_their_share_of_the_day()
    {
        await EmptyOutboxAsync();
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var people = await factory.PeopleAsync(new Person("Waits For Tomorrow"));
        await admin.BulkOkAsync(LinksUrl, LinksBody(people, false));
        var (candidate, token) = await factory.ContractSignedAsync(admin);
        (await factory.SignInductionOkAsync(token, candidate)).Dispose();
        var quota = new EmailQuota();
        Report(quota, 80);
        using var host = Host(new FakeResend { Used = 80 }, quota);

        var handled = await RunAsync(host);

        Assert.Equal(1, handled);
        var completion = await factory.QueryAsync(db => db.EmailOutbox.AsNoTracking().SingleAsync(job => job.CandidateId == candidate));
        Assert.Equal(EmailOutboxStatus.Sent, completion.Status);
        Assert.Equal(1, await CountAsync(people, EmailOutboxStatus.Pending));
        await factory.DrainOutboxAsync();
    }

    [Fact]
    [Trait("AC", "AC-53.19")]
    public async Task The_link_allowance_is_worked_out_after_the_candidate_emails_went()
    {
        await EmptyOutboxAsync();
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var people = await factory.PeopleAsync([.. Enumerable.Range(0, 6).Select(index => new Person($"After Candidate {index}"))]);
        await admin.BulkOkAsync(LinksUrl, LinksBody(people, false));
        var (candidate, token) = await factory.ContractSignedAsync(admin);
        (await factory.SignInductionOkAsync(token, candidate)).Dispose();
        var resend = new FakeResend { Used = 75 };
        var quota = new EmailQuota();
        Report(quota, 75);
        using var host = Host(resend, quota);

        await RunAsync(host);

        Assert.Equal(80, resend.Used);
        Assert.Equal([4], resend.Batches);
        await factory.DrainOutboxAsync();
    }

    [Fact]
    [Trait("AC", "AC-53.19")]
    public async Task With_more_companies_than_turns_in_a_day_the_next_run_starts_after_the_one_served_last()
    {
        await EmptyOutboxAsync();
        List<(BulkCompany Company, Guid[] Ids)> companies = [];
        for (var index = 0; index < 3; index++)
        {
            var company = await factory.CompanyAsync();
            using var scope = company.Enter();
            companies.Add((company, await QueueAsync(company, 11)));
        }

        var resend = new FakeResend();
        var quota = new EmailQuota();
        using var host = Host(resend, quota);

        // Ten link emails are left of each "day", so one company has a turn.
        for (var day = 0; day < 3; day++)
        {
            _clock.Now += TimeSpan.FromDays(1);
            resend.Used = 70;
            Report(quota, 70);
            await RunAsync(host);
        }

        foreach (var (company, ids) in companies)
        {
            Assert.Equal(10, await SentAsync(company, ids));
            company.Dispose();
        }

        await factory.DrainOutboxAsync();
    }
}
