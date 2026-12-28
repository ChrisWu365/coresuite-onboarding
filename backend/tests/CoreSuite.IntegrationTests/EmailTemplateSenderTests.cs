using System.Globalization;
using System.Net;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Features.Candidates;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.ContractKit;
using static CoreSuite.IntegrationTests.EmailTemplateKit;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.OutboxKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The three senders render from the stored templates; the seeded wording is the text sent before templates existed.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmailTemplateSenderTests(ApiFactory factory)
{
    private const string ExpiresFormat = "d MMMM yyyy HH:mm 'UTC'";

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-08.1")]
    [Trait("AC", "AC-20.4")]
    public async Task The_invitation_email_is_exactly_the_text_sent_before_templates_existed()
    {
        using var admin = await AdminAsync();
        await ResetAllAsync(admin);
        var email = UniqueEmail();

        var link = await CreateAsync(admin, email, sendEmail: true);

        var sent = Assert.Single(factory.SentTo(email));
        Assert.Equal("Please complete your candidate details", sent.Subject);
        Assert.Equal(DefaultCompany, sent.Identity);
        Assert.Equal(
            "Hello Jane Doe,\n\nPlease complete your details for the position \"Site Manager\" using this personal link:\n\n"
            + $"{link.SubmissionUrl}\n\nThe link expires on {link.ExpiresAt.ToString(ExpiresFormat, CultureInfo.InvariantCulture)}. Do not share it with anyone." + SignOff,
            sent.Body);
    }

    [Fact]
    [Trait("AC", "AC-08.1")]
    [Trait("AC", "AC-08.10")]
    [Trait("AC", "AC-20.4")]
    public async Task The_contract_email_gains_only_the_greeting_and_keeps_its_attachment()
    {
        using var admin = await AdminAsync();
        await ResetAllAsync(admin);
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var pdf = PortalTestKit.Pdf(900);
        var contract = await CreateContractOkAsync(admin, employee.Id, "Agreement 7", pdf);
        var deadline = EmployeeSiteKit.NzToday().AddDays(10);

        using var withDeadline = await SendAsync(admin, contract.Id, deadline);

        Assert.Equal(HttpStatusCode.OK, withDeadline.StatusCode);
        var sent = Assert.Single(factory.SentTo(employee.Email));
        Assert.Equal("Your employment contract: Agreement 7", sent.Subject);
        Assert.Equal(DefaultCompany, sent.Identity);
        Assert.Equal(
            $"Hello {employee.FullName},\n\nPlease find your employment contract \"Agreement 7\" attached.\n\n"
            + $"Please return it signed by {deadline.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)}." + SignOff,
            sent.Body);
        Assert.Equal(pdf, sent.Attachment!.Content.ToArray());
    }

    [Fact]
    [Trait("AC", "AC-08.1")]
    public async Task The_contract_email_without_a_deadline_has_no_trailing_blank_lines()
    {
        using var admin = await AdminAsync();
        await ResetAllAsync(admin);
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var contract = await CreateContractOkAsync(admin, employee.Id, "Agreement 8");

        using var response = await SendAsync(admin, contract.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            $"Hello {employee.FullName},\n\nPlease find your employment contract \"Agreement 8\" attached." + SignOff,
            Assert.Single(factory.SentTo(employee.Email)).Body);
    }

    [Fact]
    [Trait("AC", "AC-08.1")]
    [Trait("AC", "AC-20.4")]
    public async Task The_hs_link_email_is_exactly_the_text_sent_before_templates_existed()
    {
        using var admin = await AdminAsync();
        await ResetAllAsync(admin);
        var (employee, body, subject) = await SendHsLinkEmailAsync(admin);

        var stored = (await factory.HsLinkOfAsync(employee.Id))!;
        var url = $"{ApiFactory.SpaOrigin}/hs/{TokenIn(body)}";
        Assert.Equal("Your health and safety documents", subject);
        Assert.Equal(
            $"Hello {employee.FullName},\n\nPlease read and acknowledge your health and safety documents using this personal link:\n\n"
            + $"{url}\n\nThe link expires on {stored.ExpiresAt.ToString(ExpiresFormat, CultureInfo.InvariantCulture)}. Do not share it with anyone." + SignOff,
            body);
        // The outbox sends in a batch: each email of it keeps the company's identity (AC-34.19).
        Assert.Equal(DefaultCompany, Assert.Single(factory.SentTo(employee.Email), mail => mail.Body == body).Identity);
    }

    [Fact]
    [Trait("AC", "AC-08.3")]
    public async Task An_edited_contract_template_and_default_layout_are_used_by_the_next_contract_email()
    {
        using var admin = await AdminAsync();
        try
        {
            await SaveOkAsync(admin, EmailTemplateKey.ContractNotification, "Sign: {{ContractTitle}}", "Contract for {{Name}} attached. {{Deadline}}");
            await SaveOkAsync(admin, EmailTemplateKey.Default, null, "Dear {{Name}}\n{{Content}}\n-- HR");
            var employee = await factory.NewLegacyEmployeeAsync(admin);
            var contract = await CreateContractOkAsync(admin, employee.Id, "Agreement 9");

            using var response = await SendAsync(admin, contract.Id);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var sent = Assert.Single(factory.SentTo(employee.Email));
            Assert.Equal("Sign: Agreement 9", sent.Subject);
            Assert.Equal($"Dear {employee.FullName}\nContract for {employee.FullName} attached.\n-- HR", sent.Body);
            Assert.NotNull(sent.Attachment);
        }
        finally
        {
            await ResetAllAsync(admin);
        }
    }

    [Fact]
    [Trait("AC", "AC-08.3")]
    public async Task An_edited_hs_template_is_used_by_the_outbox_for_the_whole_batch()
    {
        using var admin = await AdminAsync();
        try
        {
            await SaveOkAsync(admin, EmailTemplateKey.HsNotification, "Read this, {{Name}}", "Link: {{Link}}");

            var (employee, body, subject) = await SendHsLinkEmailAsync(admin);

            Assert.Equal($"Read this, {employee.FullName}", subject);
            Assert.StartsWith($"Hello {employee.FullName},\n\nLink: {ApiFactory.SpaOrigin}/hs/", body, StringComparison.Ordinal);
        }
        finally
        {
            await ResetAllAsync(admin);
        }
    }

    [Fact]
    [Trait("AC", "AC-08.10")]
    public async Task A_failing_invitation_send_still_creates_the_candidate_with_an_edited_template()
    {
        using var admin = await AdminAsync();
        try
        {
            await SaveOkAsync(admin, EmailTemplateKey.Invitation, "S", "{{Link}}");
            var email = UniqueEmail(RecordingEmailSender.FailingRecipientMarker);

            var link = await CreateAsync(admin, email, sendEmail: true);

            Assert.Equal(LinkEmailResult.Failed, link.Email);
        }
        finally
        {
            await ResetAllAsync(admin);
        }
    }

    private async Task<(Modules.Hr.Features.Employees.EmployeeResponse Employee, string Body, string Subject)> SendHsLinkEmailAsync(HttpClient admin)
    {
        var document = await CreateHsOkAsync(admin);
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        await AssignHsOkAsync(admin, document.Id, employee.Id);
        await factory.DrainOutboxAsync();
        var mail = Assert.Single(factory.SentTo(employee.Email));
        return (employee, mail.Body, mail.Subject);
    }
}
