using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.EmailTemplates;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.EmailTemplateKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Save and reset lock the template row (<c>FOR UPDATE</c>), so a second change waits for the first.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmailTemplateLockTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    /// <summary>
    /// Runs <paramref name="request"/> while another connection holds <c>FOR KEY SHARE</c> on the row. The request updates the row without
    /// touching its key, so only the handler's <c>FOR UPDATE</c> conflicts with that lock; a stronger lock would also block the
    /// request's own UPDATE and pass without the handler's lock.
    /// </summary>
    private async Task<HttpResponseMessage> SendWhileRowIsLockedAsync(EmailTemplateKey key, Func<Task<HttpResponseMessage>> request)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var name = key.ToString();
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM hr.email_templates WHERE key = {name} FOR KEY SHARE");

        var pending = request();
        try
        {
            await BlockedRequest.WaitAsync(pending, TimeSpan.FromSeconds(2));
            Assert.False(pending.IsCompleted, "The request finished while another transaction held the template row.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        return await pending.WaitAsync(TimeSpan.FromSeconds(30));
    }

    [Fact]
    [Trait("AC", "AC-08.8")]
    public async Task A_save_waits_for_a_transaction_holding_the_template_row()
    {
        using var admin = await AdminAsync();
        var current = await GetOkAsync(admin, EmailTemplateKey.HsNotification);
        try
        {
            using var response = await SendWhileRowIsLockedAsync(
                EmailTemplateKey.HsNotification, () => PutAsync(admin, EmailTemplateKey.HsNotification, "Locked save", "{{Link}}", current.Version));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("Locked save", (await GetOkAsync(admin, EmailTemplateKey.HsNotification)).Subject);
        }
        finally
        {
            await ResetAllAsync(admin);
        }
    }

    [Fact]
    [Trait("AC", "AC-08.7")]
    public async Task A_reset_waits_for_a_transaction_holding_the_template_row()
    {
        using var admin = await AdminAsync();
        try
        {
            await SaveOkAsync(admin, EmailTemplateKey.HsNotification, "To be reset", "{{Link}}");

            using var response = await SendWhileRowIsLockedAsync(EmailTemplateKey.HsNotification, () => ResetAsync(admin, EmailTemplateKey.HsNotification));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Null((await GetOkAsync(admin, EmailTemplateKey.HsNotification)).EditedAt);
        }
        finally
        {
            await ResetAllAsync(admin);
        }
    }
}
