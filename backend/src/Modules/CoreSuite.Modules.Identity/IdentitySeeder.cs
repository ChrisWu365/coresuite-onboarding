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
    RoleManager<IdentityRole<Guid>> roleManager,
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
        if (!await roleManager.RoleExistsAsync(AdminControllerBase.RoleName))
        {
            Ensure(await roleManager.CreateAsync(new IdentityRole<Guid>(AdminControllerBase.RoleName)), "create the Admin role");
        }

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
            return;
        }

        // The account, its role and its membership of the default tenant become real together or not at all.
        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var user = new IdentityUser<Guid> { UserName = email, Email = email, EmailConfirmed = true };
        Ensure(await userManager.CreateAsync(user, password), "create the admin user");
        Ensure(await userManager.AddToRoleAsync(user, AdminControllerBase.RoleName), "grant the Admin role");
        dbContext.TenantMembers.Add(new TenantMember { TenantId = DefaultTenant.Id, UserId = user.Id, CreatedAt = DateTimeOffset.UtcNow });
        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private async Task SeedSpaClientAsync()
    {
        // Without the public URL the client would have no redirect URI and nobody could sign in.
        if (environment.IsProduction() && string.IsNullOrWhiteSpace(configuration["App:PublicUrl"]))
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
        var publicUrl = configuration["App:PublicUrl"]?.TrimEnd('/');
        if (!string.IsNullOrWhiteSpace(publicUrl))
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
