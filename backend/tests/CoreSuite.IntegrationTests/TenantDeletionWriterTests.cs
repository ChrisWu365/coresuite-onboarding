using System.Net;
using CoreSuite.Modules.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>Writers that still run while a company is leaving wait for its deletion and then write nothing (slice 60).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TenantDeletionWriterTests(ApiFactory factory)
{
    // Holds the company row as the deletion does, lets the request arrive at it, deletes the company and commits.
    private async Task<HttpResponseMessage> DuringTheDeletionAsync(string tenantId, Func<Task<HttpResponseMessage>> request)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var identity = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        await using var transaction = await identity.Database.BeginTransactionAsync();
        _ = await identity.Database.SqlQuery<string>($"SELECT id AS \"Value\" FROM identity.tenants WHERE id = {tenantId} FOR UPDATE").ToListAsync();
        var waiting = Task.Run(request);
        await factory.WaitForLockWaitAsync("FOR KEY SHARE");
        await DeletionKit.ErasePairAsync(scope, identity, transaction.GetDbTransaction(), tenantId);
        await transaction.CommitAsync();
        return await waiting;
    }

    [Fact]
    [Trait("AC", "AC-60.10")]
    public async Task An_export_asked_for_during_the_deletion_leaves_no_row()
    {
        var company = await factory.NewExportCompanyAsync();
        await factory.RequestAsync(company.TenantId);

        using var response = await DuringTheDeletionAsync(company.TenantId, () => factory.PrepareAsync(company));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, await factory.CountAsync("hr.data_exports", $"tenant_id = '{company.TenantId}'"));
    }

    [Fact]
    [Trait("AC", "AC-60.10")]
    public async Task A_two_factor_reset_during_the_deletion_leaves_no_history()
    {
        var company = await factory.NewExportCompanyAsync();
        var other = await factory.NewExportCompanyAsync();
        var member = await factory.MemberOfAsync(company.TenantId, other.TenantId);
        using var session = await factory.SignInAsync(member, company.TenantId);
        var administrator = await factory.PlatformAdminAsync();
        await factory.RequestAsync(company.TenantId);

        using var response = await DuringTheDeletionAsync(
            company.TenantId, () => PlatformKit.ResetTwoFactorAsync(administrator, company.TenantId, member.Id, "Lost phone"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, await factory.CountAsync("identity.audit_logs", $"tenant_id = '{company.TenantId}'"));
        Assert.Equal(1, await factory.CountAsync("identity.\"AspNetUsers\"", $"\"Id\" = '{member.Id}' AND \"TwoFactorEnabled\""));
    }
}
