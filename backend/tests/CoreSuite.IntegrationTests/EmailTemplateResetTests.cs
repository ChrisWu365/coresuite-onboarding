using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.EmailTemplates;
using static CoreSuite.IntegrationTests.EmailTemplateKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Resetting a template to the predefined wording.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmailTemplateResetTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-08.7")]
    public async Task Reset_restores_the_predefined_wording_clears_the_edit_and_is_audited()
    {
        using var admin = await AdminAsync();
        var predefined = await GetOkAsync(admin, EmailTemplateKey.ContractNotification);
        try
        {
            await SaveOkAsync(admin, EmailTemplateKey.ContractNotification, "Custom", "Custom text");

            using var response = await ResetAsync(admin, EmailTemplateKey.ContractNotification);

            Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
            var reset = await GetOkAsync(admin, EmailTemplateKey.ContractNotification);
            Assert.Equal((predefined.Subject, predefined.Body), (reset.Subject, reset.Body));
            Assert.Null(reset.EditedAt);
            Assert.Null(reset.EditedByEmail);
            var audit = (await factory.TemplateAuditAsync(EmailTemplateKey.ContractNotification)).Last();
            Assert.Equal((EmailTemplateAuditActions.Reset, AuditLog.EmailTemplateEntity), (audit.Action, audit.EntityType));
        }
        finally
        {
            await ResetAllAsync(admin);
        }
    }

    [Fact]
    [Trait("AC", "AC-20.3")]
    public async Task Reset_restores_the_default_layout_with_the_sign_off_and_footer_and_is_audited()
    {
        using var admin = await AdminAsync();
        try
        {
            await SaveOkAsync(admin, EmailTemplateKey.Default, null, "Dear {{Name}}\n{{Content}}");

            using var response = await ResetAsync(admin, EmailTemplateKey.Default);

            Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
            var reset = await GetOkAsync(admin, EmailTemplateKey.Default);
            Assert.Equal("Hello {{Name}},\n\n{{Content}}" + StoredSignOff, reset.Body);
            Assert.Null(reset.EditedAt);
            Assert.Equal(EmailTemplateAuditActions.Reset, (await factory.TemplateAuditAsync(EmailTemplateKey.Default)).Last().Action);
        }
        finally
        {
            await ResetAllAsync(admin);
        }
    }

    [Fact]
    [Trait("AC", "AC-08.7")]
    public async Task Resetting_a_template_that_is_already_predefined_changes_nothing_and_writes_no_audit_row()
    {
        using var admin = await AdminAsync();
        await ResetAllAsync(admin);
        var before = await GetOkAsync(admin, EmailTemplateKey.Default);
        var auditRows = (await factory.TemplateAuditAsync(EmailTemplateKey.Default)).Count;

        using var response = await ResetAsync(admin, EmailTemplateKey.Default);

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Snapshot(before), Snapshot(await GetOkAsync(admin, EmailTemplateKey.Default)));
        Assert.Equal(auditRows, (await factory.TemplateAuditAsync(EmailTemplateKey.Default)).Count);
    }
}
