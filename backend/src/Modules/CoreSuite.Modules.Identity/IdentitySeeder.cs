using CoreSuite.Modules.Identity.Platform;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace CoreSuite.Modules.Identity;

/// <summary>Startup initialisation for the identity schema. Safe to run on every boot; the first administrator is created on the first one only.</summary>
public sealed partial class IdentitySeeder(
    IdentityDbContext dbContext,
    UserManager<IdentityUser<Guid>> userManager,
    IOpenIddictApplicationManager applicationManager,
    IConfiguration configuration,
    IHostEnvironment environment,
    ILogger<IdentitySeeder> logger)
{
    public const string SpaClientId = "coresuite-spa";

    private const string ViteDevOrigin = "http://localhost:5173";

    public async Task RunAsync()
    {
        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("Default")))
        {
            throw new InvalidOperationException("ConnectionStrings:Default (env ConnectionStrings__Default) is not configured.");
        }

        await dbContext.Database.MigrateAsync();
        await SeedAdminAsync();
        await SeedSpaClientAsync();
    }

    private async Task SeedAdminAsync()
    {
        var email = configuration["ADMIN_EMAIL"];
        var password = configuration["ADMIN_PASSWORD"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            // A production system without an administrator is unusable, so refuse to start.
            if (environment.IsProduction())
            {
                throw new InvalidOperationException("ADMIN_EMAIL and ADMIN_PASSWORD must be set in Production.");
            }

            LogNoAdminSeeded();
            return;
        }

        // First set-up only (AC-29.34, AC-29.38): once any account exists the rights are never given again, whatever
        // ADMIN_EMAIL says, so an administrator who was removed on purpose stays removed. A locked-out administrator is
        // restored on the server with deploy/restore-admin.sql.
        if (await userManager.Users.AnyAsync())
        {
            await GrantPlatformRightOnceAsync(email);
            return;
        }

        // The account and its Owner membership of the default tenant become real together or not at all (the global Admin role is gone, AC-31.9).
        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var user = new IdentityUser<Guid> { UserName = email, Email = email, EmailConfirmed = true };
        Ensure(await userManager.CreateAsync(user, password), "create the admin user");
        var ownerRole = await dbContext.TenantRoles.SingleAsync(role => role.TenantId == DefaultTenant.Id && role.SystemKey == SystemRole.Owner);
        dbContext.TenantMembers.Add(new TenantMember { TenantId = DefaultTenant.Id, UserId = user.Id, RoleId = ownerRole.Id, CreatedAt = DateTimeOffset.UtcNow });
        // The platform right is a second, separate right of the same account (AC-34.1), given in the same transaction.
        AddPlatformRight(user.Id);
        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    /// <summary>
    /// The installation predates slice 34: the <c>ADMIN_EMAIL</c> account gets the platform right once. The history row is the memory
    /// of that: when it exists the right was given before, and an administrator who lost it on purpose never gets it back from a restart.
    /// </summary>
    private async Task GrantPlatformRightOnceAsync(string email)
    {
        if (await dbContext.AuditLogs.AnyAsync(log => log.Action == AuditAction.PlatformAdminGranted))
        {
            return;
        }

        // The audit row is the only memory of an earlier grant. Without an account for ADMIN_EMAIL nothing is granted yet;
        // if that account appears later, it gets the right once.
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return;
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        AddPlatformRight(user.Id);
        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private void AddPlatformRight(Guid userId)
    {
        var now = DateTimeOffset.UtcNow;
        dbContext.PlatformAdmins.Add(new PlatformAdmin { UserId = userId, GrantedAt = now });
        dbContext.AuditLogs.Add(AuditLog.Create(userId, AuditAction.PlatformAdminGranted, now, subjectId: userId));
    }

    private async Task SeedSpaClientAsync()
    {
        // Without the public URL the client would have no redirect URI and nobody could sign in.
        if (environment.IsProduction() && PublicUrl.Configured(configuration) is null)
        {
            throw new InvalidOperationException("App:PublicUrl (env App__PublicUrl) must be set in Production.");
        }

        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = SpaClientId,
            ClientType = ClientTypes.Public,
            ConsentType = ConsentTypes.Implicit,
            DisplayName = "CoreSuite",
            Permissions =
            {
                Permissions.Endpoints.Authorization,
                Permissions.Endpoints.Token,
                Permissions.Endpoints.EndSession,
                Permissions.GrantTypes.AuthorizationCode,
                Permissions.GrantTypes.RefreshToken,
                Permissions.ResponseTypes.Code,
                Permissions.Scopes.Profile,
                // Grants nothing and puts no claim in any token; kept so sessions and open tabs from before slice 31 keep working
                // (they request it and refresh tokens live 14 days). Slice 32 removes it.
                Permissions.Scopes.Roles,
            },
            Requirements = { Requirements.Features.ProofKeyForCodeExchange },
        };

        // The SPA is served from the public origin (Caddy in production, the Vite dev server in Development).
        foreach (var origin in SpaOrigins())
        {
            descriptor.RedirectUris.Add(new Uri($"{origin}/auth/callback"));
            descriptor.PostLogoutRedirectUris.Add(new Uri($"{origin}/"));
        }

        // Always overwrite, so a changed public URL takes effect on the next restart.
        var existing = await applicationManager.FindByClientIdAsync(SpaClientId);
        if (existing is null)
        {
            await applicationManager.CreateAsync(descriptor);
        }
        else
        {
            await applicationManager.UpdateAsync(existing, descriptor);
        }
    }

    private IEnumerable<string> SpaOrigins()
    {
        var publicUrl = PublicUrl.Configured(configuration);
        if (publicUrl is not null)
        {
            yield return publicUrl;
        }

        if (environment.IsDevelopment() && publicUrl != ViteDevOrigin)
        {
            yield return ViteDevOrigin;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "ADMIN_EMAIL / ADMIN_PASSWORD are not set; no admin user was seeded.")]
    private partial void LogNoAdminSeeded();

    private static void Ensure(IdentityResult result, string action)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(error => error.Description));
            throw new InvalidOperationException($"Could not {action}: {errors}");
        }
    }
}
