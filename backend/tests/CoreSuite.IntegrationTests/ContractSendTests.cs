using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.Contracts;
using static CoreSuite.IntegrationTests.ContractKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Sending a contract: the email with the PDF, and the refusals that send nothing.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class ContractSendTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static DateOnly NzToday => EmployeeSiteKit.NzToday();

    [Fact]
    [Trait("AC", "AC-04.6")]
    public async Task Sending_emails_the_unsigned_pdf_once_and_marks_the_contract_sent_with_its_sign_by_date()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var pdf = Pdf(1200);
        var contract = await CreateContractOkAsync(admin, employee.Id, pdf: pdf);
        var before = factory.EmailSender.Sent.Count;
        var expiresOn = NzToday.AddDays(14);
        var sentAfter = DateTimeOffset.UtcNow.AddSeconds(-5);

        using var response = await SendAsync(admin, contract.Id, expiresOn);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<ContractResponse>())!;
        Assert.Equal(ContractStatus.Sent, body.Status);
        Assert.Equal(expiresOn, body.ExpiresOn);
        var email = Assert.Single(factory.EmailSender.Sent.Skip(before));
        Assert.Equal((await factory.EmployeeAsync(employee.Id)).Email, email.To);
        Assert.Equal("application/pdf", email.Attachment!.ContentType);
        Assert.Equal(contract.UnsignedDocument.OriginalFileName, email.Attachment.FileName);
        Assert.Equal(pdf, email.Attachment.Content.ToArray());
        var stored = Assert.Single(await factory.ContractsOfAsync(employee.Id));
        Assert.Equal(ContractStatus.Sent, stored.Status);
        Assert.Equal(expiresOn, stored.ExpiresOn);
        Assert.True(stored.SentAt > sentAfter && stored.SentAt <= DateTimeOffset.UtcNow);
        Assert.Equal(TimeSpan.Zero, stored.SentAt!.Value.Offset);
        var log = (await factory.ContractAuditAsync(contract.Id)).Last();
        Assert.Equal(ContractAuditActions.Sent, log.Action);
        Assert.Equal("ReadyToSend", log.FromStatus);
        Assert.Equal("Sent", log.ToStatus);
    }

    [Fact]
    [Trait("AC", "AC-04.6")]
    public async Task Sending_without_a_sign_by_date_stores_none()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);

        using var response = await SendAsync(admin, contract.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null((await response.Content.ReadFromJsonAsync<ContractResponse>())!.ExpiresOn);
        Assert.Null(Assert.Single(await factory.ContractsOfAsync(employee.Id)).ExpiresOn);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [Trait("AC", "AC-04.6")]
    public async Task A_sign_by_date_that_is_not_after_today_returns_400_and_sends_nothing(int daysFromToday)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);
        var before = factory.EmailSender.Attempts;

        using var response = await SendAsync(admin, contract.Id, NzToday.AddDays(daysFromToday));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("after today", await EmployeeSiteKit.ErrorAsync(response, "expiresOn"));
        Assert.Equal(before, factory.EmailSender.Attempts);
        Assert.Equal(ContractStatus.ReadyToSend, Assert.Single(await factory.ContractsOfAsync(employee.Id)).Status);
    }

    [Fact]
    [Trait("AC", "AC-04.7")]
    public async Task A_failing_mail_server_returns_502_and_changes_nothing()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);
        factory.EmailSender.BeforeSend = () => throw new InvalidOperationException("mail server down");
        HttpResponseMessage response;
        try
        {
            response = await SendAsync(admin, contract.Id, NzToday.AddDays(7));
        }
        finally
        {
            factory.EmailSender.BeforeSend = null;
        }

        using (response)
        {
            Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
            var detail = problem.GetProperty("detail").GetString();
            Assert.Contains("could not be sent", detail);
            Assert.DoesNotContain("mail server down", detail);
        }

        var stored = Assert.Single(await factory.ContractsOfAsync(employee.Id));
        Assert.Equal(ContractStatus.ReadyToSend, stored.Status);
        Assert.Null(stored.SentAt);
        Assert.Null(stored.ExpiresOn);
        Assert.DoesNotContain(await factory.ContractAuditAsync(contract.Id), log => log.Action == ContractAuditActions.Sent);
        // Nothing was lost: the same contract can be sent once the mail server is back.
        using var retry = await SendAsync(admin, contract.Id);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
    }

    [Theory]
    [InlineData(ContractStatus.Sent)]
    [InlineData(ContractStatus.Signed)]
    [InlineData(ContractStatus.Cancelled)]
    [InlineData(ContractStatus.Expired)]
    [Trait("AC", "AC-04.8")]
    public async Task Sending_a_contract_that_is_not_ready_returns_409_and_emails_nobody(ContractStatus status)
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);
        await factory.MoveToAsync(status, contract.Id);
        var before = factory.EmailSender.Attempts;

        using var response = await SendAsync(admin, contract.Id, NzToday.AddDays(7));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("This is not possible while the status of the contract is", await EmployeeSiteKit.ErrorAsync(response, "status"));
        Assert.Equal(before, factory.EmailSender.Attempts);
        Assert.Equal(status, Assert.Single(await factory.ContractsOfAsync(employee.Id)).Status);
        Assert.DoesNotContain(await factory.ContractAuditAsync(contract.Id), log => log.Action == ContractAuditActions.Sent);
    }

    [Fact]
    [Trait("AC", "AC-04.15")]
    public async Task Sending_a_lapsed_sent_contract_records_the_expiry_and_returns_409()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);
        await factory.MoveToLapsedSentAsync(contract.Id);
        var before = factory.EmailSender.Attempts;

        using var response = await SendAsync(admin, contract.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertExpiredAsync(employee.Id, contract.Id, before);
    }

    [Fact]
    [Trait("AC", "AC-04.15")]
    public async Task Cancelling_a_lapsed_sent_contract_records_the_expiry_and_returns_409()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);
        await factory.MoveToLapsedSentAsync(contract.Id);
        var before = factory.EmailSender.Attempts;

        using var response = await CancelAsync(admin, contract.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("now Expired", await EmployeeSiteKit.ErrorAsync(response, "status"));
        await AssertExpiredAsync(employee.Id, contract.Id, before);
    }

    private async Task AssertExpiredAsync(Guid employeeId, Guid contractId, int attemptsBefore)
    {
        // The expiry is committed even though the request was refused.
        Assert.Equal(ContractStatus.Expired, Assert.Single(await factory.ContractsOfAsync(employeeId)).Status);
        var log = Assert.Single(await factory.ContractAuditAsync(contractId), row => row.Action == ContractAuditActions.Expired);
        Assert.Equal("Sent", log.FromStatus);
        Assert.Equal("Expired", log.ToStatus);
        Assert.Equal(attemptsBefore, factory.EmailSender.Attempts);
    }

    [Fact]
    [Trait("AC", "AC-04.18")]
    public async Task Sending_an_unknown_contract_returns_404()
    {
        using var admin = await AdminAsync();

        using var response = await SendAsync(admin, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-04.18")]
    public async Task Unauthenticated_send_returns_401_and_sends_nothing()
    {
        using var client = factory.CreateClient();
        var before = factory.EmailSender.Attempts;

        using var response = await SendAsync(client, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(before, factory.EmailSender.Attempts);
    }

    [Fact]
    [Trait("AC", "AC-04.18")]
    public async Task A_user_without_a_membership_cannot_send_and_the_contract_stays_ready()
    {
        using var admin = await AdminAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id);
        using var staff = await factory.CreateStaffClientAsync();
        var before = factory.EmailSender.Attempts;

        using var response = await SendAsync(staff, contract.Id);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(before, factory.EmailSender.Attempts);
        Assert.Equal(ContractStatus.ReadyToSend, Assert.Single(await factory.ContractsOfAsync(employee.Id)).Status);
    }
}
