using System.Net;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Identity;
using CoreSuite.SharedKernel;
using Finbuckle.MultiTenant.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoreSuite.IntegrationTests;

/// <summary>What a limit must not break, and what it must also stop (slice 55).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class SiteLimitElsewhereTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-55.18")]
    [Trait("AC", "AC-55.20")]
    public async Task Portal_and_worker_keep_working_and_a_limit_ends_the_right_to_export()
    {
        var company = await factory.NewSiteCompanyAsync();
        using var working = TenantScopeKit.Working(company.TenantId);
        Task<bool> MayExportAsync() => ScopedAsync(provider => provider.GetRequiredService<IDataExportMembers>()
            .MayExportAsync(company.Supervisor.Id, company.TenantId, CancellationToken.None));
        await factory.LimitAsync(company, company.SiteA);

        // The check beside a running download asks this every 30 seconds.
        Assert.False(await MayExportAsync());
        using var email = await company.Client.PostAsync($"/api/admin/employees/{company.Own.Id}/hs-link/email", null);
        Assert.Equal(HttpStatusCode.Accepted, email.StatusCode);
        await factory.DrainOutboxAsync();
        Assert.Contains(factory.EmailSender.Sent, mail => mail.To == company.Own.Email);
        using var anonymous = factory.CreateClient();
        var token = await HsPortalKit.LinkTokenAsync(company.Owner, company.Other.Id);
        var portal = await HsPortalKit.GetPortalOkAsync(anonymous, token);
        Assert.NotNull(portal);

        await factory.UnlimitAsync(company);
    }

    [Fact]
    [Trait("AC", "AC-55.8")]
    public async Task Rolling_back_is_refused_in_both_modules_while_somebody_is_limited()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(factory.OwnerConnectionString) { Database = $"migration_{Guid.NewGuid():N}" }.ConnectionString;
        var options = new DbContextOptionsBuilder<IdentityDbContext>();
        options.UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", IdentityDbContext.Schema));
        options.UseOpenIddict<Guid>();
        await using var identity = new IdentityDbContext(options.Options);
        await using var hr = new HrDbContext(new AsyncLocalMultiTenantContextAccessor<TenantInfo>(), new DbContextOptionsBuilder<HrDbContext>()
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", HrDbContext.Schema)).Options);
        try
        {
            await identity.Database.MigrateAsync();
            await hr.Database.MigrateAsync();
            await using (var transaction = await identity.Database.BeginTransactionAsync())
            {
                await identity.Database.ExecuteSqlAsync($"SET LOCAL session_replication_role = replica");
                await identity.Database.ExecuteSqlAsync($"""
                    INSERT INTO identity.tenant_members (tenant_id, user_id, role_id, created_at, site_limited)
                    VALUES ('t', {Guid.NewGuid()}, {Guid.NewGuid()}, now(), true)
                    """);
                await transaction.CommitAsync();
            }

            async Task RefusedInBothAsync()
            {
                var refusedHr = await Assert.ThrowsAsync<PostgresException>(() => hr.GetService<IMigrator>().MigrateAsync("Slice63EncryptedNotes"));
                var refusedIdentity = await Assert.ThrowsAsync<PostgresException>(() => identity.GetService<IMigrator>().MigrateAsync("Slice60TenantDeletion"));
                Assert.All(new[] { refusedHr, refusedIdentity }, refused => Assert.StartsWith("Rolling back is refused", refused.MessageText, StringComparison.Ordinal));
            }

            await RefusedInBothAsync();

            await identity.Database.ExecuteSqlAsync($"UPDATE identity.tenant_members SET site_limited = false");
            // An open invitation with a limit alone is enough.
            await using (var transaction = await identity.Database.BeginTransactionAsync())
            {
                await identity.Database.ExecuteSqlAsync($"SET LOCAL session_replication_role = replica");
                await identity.Database.ExecuteSqlAsync($"""
                    INSERT INTO identity.tenant_invitations (id, tenant_id, email, normalized_email, role_id, token_hash, status,
                        expires_at, invited_by, created_at, created_by, updated_at, updated_by, site_limited)
                    VALUES ({Guid.NewGuid()}, 't', 'a@b.test', 'A@B.TEST', {Guid.NewGuid()}, 'h', 'Pending',
                        now(), {Guid.NewGuid()}, now(), 'x', now(), 'x', true)
                    """);
                await transaction.CommitAsync();
            }

            await RefusedInBothAsync();
            await identity.Database.ExecuteSqlAsync($"UPDATE identity.tenant_invitations SET status = 'Revoked'");
            await hr.GetService<IMigrator>().MigrateAsync("Slice63EncryptedNotes");
            await identity.GetService<IMigrator>().MigrateAsync("Slice60TenantDeletion");
        }
        finally
        {
            await hr.Database.EnsureDeletedAsync();
        }
    }

    private async Task<T> ScopedAsync<T>(Func<IServiceProvider, Task<T>> read)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider);
    }
}
