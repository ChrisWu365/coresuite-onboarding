using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.EmployeeOffboardingKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.HsPortalKit;
using static CoreSuite.IntegrationTests.OutboxKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// An employee whose status is not eligible for H&amp;S work (offboarding or inactive) gets no link, no link email, no
/// assignment and no portal access. Needs a lifecycle status past <c>Active</c>, which Slice 06 introduced.
/// </summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeeIneligibleTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-05.8")]
    public async Task The_link_and_the_link_email_are_refused_with_409_and_nothing_is_written()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewInactiveEmployeeAsync(admin);

        using var link = await admin.PostAsync(LinkUrl(employee.Id), null);
        using var email = await admin.PostAsync(EmailUrl(employee.Id), null);

        foreach (var response in new[] { link, email })
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("An employee in this status has no H&S link.", await EmployeeSiteKit.ErrorAsync(response, "status"));
        }

        Assert.Null(await factory.HsLinkOfAsync(employee.Id));
        Assert.Empty(await factory.JobsOfAsync(employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.8")]
    public async Task An_explicitly_listed_ineligible_employee_refuses_the_whole_assignment()
    {
        using var admin = await AdminAsync();
        var eligible = await factory.NewEmployeeAsync(admin);
        var leaving = await factory.NewOffboardingEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);

        using var response = await AssignHsAsync(admin, document.Id, new { employeeIds = new[] { eligible.Id, leaving.Id } });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("An employee in this status cannot be assigned an H&S document. Nobody was assigned.", await EmployeeSiteKit.ErrorAsync(response, "status"));
        Assert.Empty(await factory.AcksOfDocumentAsync(document.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.8")]
    public async Task Assign_all_leaves_out_ineligible_employees_and_queues_no_email_for_them()
    {
        using var admin = await AdminAsync();
        var leaving = await factory.NewOffboardingEmployeeAsync(admin);
        var eligible = await factory.NewEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);

        using var response = await AssignHsAsync(admin, document.Id, new { all = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await factory.AcksOfAsync(document.Id, leaving.Id));
        Assert.Single(await factory.AcksOfAsync(document.Id, eligible.Id));
        Assert.DoesNotContain(await factory.JobsOfAsync(leaving.Id), job => job.Status == EmailOutboxStatus.Pending && job.CreatedAt > DateTimeOffset.UtcNow.AddMinutes(-1));
        await factory.DrainOutboxAsync();
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task The_sender_fails_the_attempt_for_an_ineligible_employee_without_an_email_or_a_link()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        var employee = await factory.NewInactiveEmployeeAsync(admin);
        var jobId = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Pending, DateTimeOffset.UtcNow.AddMinutes(-1));
        var attempts = factory.EmailSender.Attempts;
        // The candidate's completion email went to the same address when it was activated: only new mail counts.
        var sentBefore = factory.SentTo(employee.Email).Count();

        await factory.DrainOutboxAsync();

        var job = await factory.JobAsync(jobId);
        Assert.Equal((EmailOutboxStatus.Pending, 1, EmailOutboxProcessor.NotEligibleCode), (job.Status, job.Attempts, job.LastError));
        Assert.Equal(attempts, factory.EmailSender.Attempts);
        Assert.Equal(sentBefore, factory.SentTo(employee.Email).Count());
        Assert.Null(await factory.HsLinkOfAsync(employee.Id));
    }

    [Fact]
    [Trait("AC", "AC-05.11")]
    public async Task The_sender_waits_for_a_status_change_in_flight_and_then_refuses_the_send()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        var employee = await factory.NewActiveEmployeeAsync(admin);
        var jobId = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Pending, DateTimeOffset.UtcNow.AddMinutes(-1));
        var sentBefore = factory.SentTo(employee.Email).Count();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // The status flips through the entity inside a transaction that is not committed yet.
        var held = await db.Employees.SingleAsync(row => row.Id == employee.Id);
        held.StartOffboarding(new DateOnly(2026, 3, 31), null, EmployeeSiteKit.NzToday());
        await db.SaveChangesAsync();

        var run = factory.ProcessAsync();
        try
        {
            await BlockedRequest.WaitAsync(run, TimeSpan.FromSeconds(2));
            Assert.False(run.IsCompleted, "The sender finished while a status change of the employee was in flight.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        await run.WaitAsync(TimeSpan.FromSeconds(30));
        var job = await factory.JobAsync(jobId);
        Assert.Equal((1, EmailOutboxProcessor.NotEligibleCode), (job.Attempts, job.LastError));
        Assert.Equal(sentBefore, factory.SentTo(employee.Email).Count());
        Assert.Null(await factory.HsLinkOfAsync(employee.Id));
        await factory.DrainOutboxAsync();
    }

    [Fact]
    [Trait("AC", "AC-05.15")]
    public async Task A_link_of_an_employee_who_became_ineligible_returns_403_locked_on_every_public_endpoint()
    {
        using var admin = await AdminAsync();
        // The document comes after the employee: one that existed at the activation is acknowledged or pending from the start.
        var employee = await factory.NewEmployeeAsync(admin);
        var document = await CreateHsOkAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id);
        var ackId = await factory.AckIdAsync(document.Id, employee.Id, 1);
        var token = await LinkTokenAsync(admin, employee.Id);
        await StartOffboardingOkAsync(admin, employee.Id);
        using var client = factory.CreateClient();

        using var get = await client.GetAsync(PortalUrl(token));
        using var content = await client.GetAsync($"{ItemUrl(token, ackId)}/content");
        using var acknowledge = await client.PostAsync(ItemUrl(token, ackId), null);

        Assert.Equal("locked", await ForbiddenReasonAsync(get));
        Assert.Equal("locked", await ForbiddenReasonAsync(content));
        Assert.Equal("locked", await ForbiddenReasonAsync(acknowledge));
        Assert.Equal(CoreSuite.Modules.Hr.HsDocuments.HsAcknowledgementStatus.Pending, (await factory.AcksOfAsync(document.Id, employee.Id)).Single().Status);
        await factory.DrainOutboxAsync();
    }
}
