using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.Modules.Hr.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Npgsql;
using static CoreSuite.IntegrationTests.CandidatesApiTests;
using static CoreSuite.IntegrationTests.EmailTemplateKit;
using static CoreSuite.IntegrationTests.PlatformKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The company's name in the predefined sign-off and as a placeholder anywhere (slice 42, AC-34.19, AC-34.22).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class CompanyNameTemplateTests(ApiFactory factory)
{
    private const string OldSignOff = "Hello {{Name}},\n\n{{Content}}\n\nKind regards,\nThe HR team\n\nFooter";

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private async Task<string> ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(factory.OwnerConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToString(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static string Insert(string tenant, string key, string body, bool edited) =>
        $"""
        INSERT INTO hr.email_templates (id, tenant_id, key, subject, body, edited_at, created_at, created_by, updated_at, updated_by)
        VALUES ('{Guid.NewGuid()}', '{tenant}', '{key}', NULL, '{body.Replace("'", "''", StringComparison.Ordinal)}', {(edited ? "now()" : "NULL")}, now(), 'test', now(), 'test')
        """;

    private Task<string> BodyAsync(string tenant, string key) => ExecuteAsync($"SELECT body FROM hr.email_templates WHERE tenant_id = '{tenant}' AND key = '{key}'");

    [Fact]
    [Trait("AC", "AC-34.22")]
    public async Task The_migration_changes_only_the_Default_layouts_nobody_edited_and_its_Down_restores_them()
    {
        var unedited = $"mig-{Guid.NewGuid():N}";
        var edited = $"mig-{Guid.NewGuid():N}";
        var other = $"mig-{Guid.NewGuid():N}";
        var migration = new Slice42CompanyNameSignOff();
        var up = migration.UpOperations.OfType<SqlOperation>().Single().Sql;
        var down = migration.DownOperations.OfType<SqlOperation>().Single().Sql;
        try
        {
            await ExecuteAsync(Insert(unedited, "Default", OldSignOff, edited: false));
            await ExecuteAsync(Insert(edited, "Default", OldSignOff, edited: true));
            await ExecuteAsync(Insert(other, "Invitation", OldSignOff, edited: false));

            await ExecuteAsync(up);

            Assert.Equal(OldSignOff.Replace("The HR team", "{{CompanyName}}", StringComparison.Ordinal), await BodyAsync(unedited, "Default"));
            Assert.Equal(OldSignOff, await BodyAsync(edited, "Default"));
            Assert.Equal(OldSignOff, await BodyAsync(other, "Invitation"));

            await ExecuteAsync(down);

            Assert.Equal(OldSignOff, await BodyAsync(unedited, "Default"));
            Assert.Equal(OldSignOff, await BodyAsync(edited, "Default"));
        }
        finally
        {
            await ExecuteAsync($"DELETE FROM hr.email_templates WHERE tenant_id IN ('{unedited}', '{edited}', '{other}')");
        }
    }

    [Fact]
    [Trait("AC", "AC-34.22")]
    public async Task A_company_made_on_the_platform_starts_with_the_placeholder_in_its_Default_layout()
    {
        var tenant = await CreateOkAsync(await factory.PlatformAdminAsync());

        var body = await BodyAsync(tenant.Id, "Default");

        Assert.Equal("Hello {{Name}},\n\n{{Content}}" + StoredSignOff, body);
    }

    [Fact]
    [Trait("AC", "AC-34.22")]
    public async Task A_template_may_use_the_placeholder_anywhere_and_the_sent_email_has_the_companys_name_there()
    {
        using var admin = await AdminAsync();
        await ResetAllAsync(admin);
        try
        {
            await SaveOkAsync(admin, EmailTemplateKey.Invitation, "From {{CompanyName}}: hello", "{{CompanyName}} invites you: {{Link}}");
            var email = UniqueEmail();

            await CreateAsync(admin, email, sendEmail: true);

            var sent = Assert.Single(factory.SentTo(email));
            Assert.Equal("From A Company: hello", sent.Subject);
            Assert.Contains("A Company invites you: ", sent.Body, StringComparison.Ordinal);
            Assert.EndsWith(SignOff, sent.Body, StringComparison.Ordinal);
        }
        finally
        {
            await ResetAllAsync(admin);
        }
    }

    [Fact]
    [Trait("AC", "AC-34.19")]
    [Trait("AC", "AC-34.20")]
    public async Task The_reply_to_set_on_the_company_goes_with_its_emails_and_clearing_it_removes_it()
    {
        using var admin = await AdminAsync();
        await ExecuteAsync($"UPDATE identity.tenants SET reply_to = 'people@acme.example' WHERE id = '{CoreSuite.SharedKernel.DefaultTenant.Id}'");
        try
        {
            var withReplyTo = UniqueEmail();
            await CreateAsync(admin, withReplyTo, sendEmail: true);
            await ExecuteAsync($"UPDATE identity.tenants SET reply_to = NULL WHERE id = '{CoreSuite.SharedKernel.DefaultTenant.Id}'");
            var without = UniqueEmail();
            await CreateAsync(admin, without, sendEmail: true);

            Assert.Equal(new CoreSuite.SharedKernel.EmailSenderIdentity("A Company", "people@acme.example"), Assert.Single(factory.SentTo(withReplyTo)).Identity);
            Assert.Equal(DefaultCompany, Assert.Single(factory.SentTo(without)).Identity);
        }
        finally
        {
            await ExecuteAsync($"UPDATE identity.tenants SET reply_to = NULL WHERE id = '{CoreSuite.SharedKernel.DefaultTenant.Id}'");
        }
    }

    [Fact]
    [Trait("AC", "AC-34.19")]
    public async Task Account_emails_keep_the_platforms_sender_with_no_company_name()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin, status: "Active");
        var invited = MembersKit.NewEmail();

        (await InviteOwnerAsync(admin, tenant.Id, invited)).Dispose();

        Assert.Null(MembersKit.MailTo(factory, invited).Identity);
    }
}
