using CoreSuite.Modules.Identity.Export;
using CoreSuite.Modules.Identity.Features.Me;
using CoreSuite.Modules.Identity.Features.Members;
using CoreSuite.Modules.Identity.Features.Members.ChangeMemberRole;
using CoreSuite.Modules.Identity.Features.Members.InviteMember;
using CoreSuite.Modules.Identity.Features.Members.LeaveTenant;
using CoreSuite.Modules.Identity.Features.Members.ListMembers;
using CoreSuite.Modules.Identity.Features.Members.RemoveMember;
using CoreSuite.Modules.Identity.Features.Members.ResendInvitation;
using CoreSuite.Modules.Identity.Features.Members.RevokeInvitation;
using CoreSuite.Modules.Identity.Features.Members.SetMemberSites;
using CoreSuite.Modules.Identity.Features.Roles.CreateRole;
using CoreSuite.Modules.Identity.Features.Roles.DeleteRole;
using CoreSuite.Modules.Identity.Features.Roles.ListRoles;
using CoreSuite.Modules.Identity.Features.Roles.UpdateRole;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.Modules.Identity.Features.Platform.CancelTenantDeletion;
using CoreSuite.Modules.Identity.Features.Platform.ChangeTenantExpiry;
using CoreSuite.Modules.Identity.Features.Platform.ChangeTenantReplyTo;
using CoreSuite.Modules.Identity.Features.Platform.ChangeTenantStatus;
using CoreSuite.Modules.Identity.Features.Platform.CreateTenant;
using CoreSuite.Modules.Identity.Features.Platform.GetTenant;
using CoreSuite.Modules.Identity.Features.Platform.InviteOwner;
using CoreSuite.Modules.Identity.Features.Platform.ListDeletedTenants;
using CoreSuite.Modules.Identity.Features.Platform.ListTenantMembers;
using CoreSuite.Modules.Identity.Features.Platform.ListTenants;
using CoreSuite.Modules.Identity.Features.Platform.RenameTenant;
using CoreSuite.Modules.Identity.Features.Platform.ResendOwnerInvitation;
using CoreSuite.Modules.Identity.Features.Platform.ResetMemberTwoFactor;
using CoreSuite.Modules.Identity.Features.Platform.RevokeOwnerInvitation;
using CoreSuite.Modules.Identity.Features.Platform.ScheduleTenantDeletion;
using CoreSuite.Modules.Identity.Platform;
using CoreSuite.Modules.Identity.Platform.Deletion;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using CoreSuite.SharedKernel.Database;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.Modules.Identity;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services)
    {
        services.AddScoped<AuditInterceptor>();
        services.AddDbContext<IdentityDbContext>((provider, options) =>
        {
            // Read lazily: the build-time OpenAPI export boots the app without a connection string.
            var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString("Default");
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", IdentityDbContext.Schema));
            options.UseOpenIddict<Guid>();
            // Stamps the audit columns of Tenant.
            options.AddInterceptors(provider.GetRequiredService<AuditInterceptor>());
        });

        services.AddIdentity<IdentityUser<Guid>, IdentityRole<Guid>>(options =>
            {
                options.User.RequireUniqueEmail = true;
                // Stated explicitly (they are also the Identity defaults): 5 wrong passwords lock the account for 5 minutes.
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                // AC-32.8: the length is the rule, safe because every member signs in with two factors; no character types are demanded.
                // The email and the common list are checked by AccountPasswordValidator.
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
            })
            .AddEntityFrameworkStores<IdentityDbContext>()
            .AddDefaultTokenProviders()
            // Slice 32: every member signs in with two factors; the secrets are protected; a code is accepted once.
            .AddSignInManager<TwoFactorSignInManager>()
            .AddTokenProvider<TotpAuthenticatorProvider>(TokenOptions.DefaultAuthenticatorProvider);
        services.AddAccountSecurity();

        // The Identity cookie only carries the user from the login page to /connect/authorize.
        services.ConfigureApplicationCookie(options => options.LoginPath = "/account/login");

        services.AddOpenIddict().AddCore(options =>
            options.UseEntityFrameworkCore().UseDbContext<IdentityDbContext>().ReplaceDefaultEntities<Guid>());

        services.AddScoped<TokenPrincipalFactory>();
        services.AddScoped<IdentitySeeder>();
        services.AddScoped<TenantAccessGuard>();
        services.AddScoped<CurrentMember>();
        services.AddScoped<ICurrentMember>(provider => provider.GetRequiredService<CurrentMember>());
        services.AddScoped<ITenantDirectory, TenantDirectory>();
        services.AddScoped<InvitationAcceptance>();
        services.AddScoped<GetMeHandler>();
        // Data export (slice 51): the exporting module asks for what it needs of accounts and memberships.
        services.AddScoped<AuthenticatorCodeCheck>();
        services.AddScoped<IDataExportMembers, DataExportMembers>();
        services.AddScoped<ITenantExportSource, IdentityExportSource>();

        // Members slices.
        services.AddScoped<InvitationMail>();
        services.AddScoped<ListMembersHandler>();
        services.AddScoped<InviteMemberHandler>();
        services.AddScoped<ResendInvitationHandler>();
        services.AddScoped<RevokeInvitationHandler>();
        services.AddScoped<ChangeMemberRoleHandler>();
        services.AddScoped<RemoveMemberHandler>();
        services.AddScoped<LeaveTenantHandler>();
        services.AddScoped<SetMemberSitesHandler>();
        // Roles slices (slice 35).
        services.AddScoped<ListRolesHandler>();
        services.AddScoped<CreateRoleHandler>();
        services.AddScoped<UpdateRoleHandler>();
        services.AddScoped<DeleteRoleHandler>();
        services.AddSingleton<IValidator<CreateRoleRequest>, CreateRoleValidator>();
        services.AddSingleton<IValidator<UpdateRoleRequest>, UpdateRoleValidator>();
        // Platform slices (slice 34).
        services.AddSingleton<IValidator<CreateTenantRequest>, CreateTenantValidator>();
        services.AddSingleton<IValidator<RenameTenantRequest>, RenameTenantValidator>();
        services.AddSingleton<IValidator<ChangeTenantStatusRequest>, ChangeTenantStatusValidator>();
        services.AddSingleton<IValidator<InviteOwnerRequest>, InviteOwnerValidator>();
        services.AddSingleton<IValidator<ResetMemberTwoFactorRequest>, ResetMemberTwoFactorValidator>();
        services.AddSingleton<IValidator<ChangeTenantReplyToRequest>, ChangeTenantReplyToValidator>();
        services.AddScoped<PlatformAccess>();
        services.AddScoped<ListTenantsHandler>();
        services.AddScoped<CreateTenantHandler>();
        services.AddScoped<GetTenantHandler>();
        services.AddScoped<RenameTenantHandler>();
        services.AddScoped<ChangeTenantStatusHandler>();
        services.AddScoped<ChangeTenantExpiryHandler>();
        services.AddScoped<InviteOwnerHandler>();
        services.AddScoped<ResendOwnerInvitationHandler>();
        services.AddScoped<RevokeOwnerInvitationHandler>();
        services.AddScoped<ListTenantMembersHandler>();
        services.AddScoped<ResetMemberTwoFactorHandler>();
        services.AddScoped<ChangeTenantReplyToHandler>();
        // Company deletion (slice 60).
        services.AddSingleton<IValidator<ScheduleTenantDeletionRequest>, ScheduleTenantDeletionValidator>();
        services.AddScoped<ScheduleTenantDeletionHandler>();
        services.AddScoped<CancelTenantDeletionHandler>();
        services.AddScoped<ListDeletedTenantsHandler>();
        services.AddCompanyDeletion();
        // Validators are found by ValidateRequestAttribute through IValidator<TRequest>.
        services.AddSingleton<IValidator<InviteMemberRequest>, InviteMemberValidator>();
        services.AddSingleton<IValidator<ChangeMemberRoleRequest>, ChangeMemberRoleValidator>();
        services.AddSingleton<IValidator<SetMemberSitesRequest>, SetMemberSitesValidator>();
        return services;
    }

    /// <summary>
    /// Applies pending migrations and seeds the admin user and the SPA client, with the owner's connection (Slice 30);
    /// then grants the application role the tables of the <c>identity</c> schema, so a table a migration just added is usable.
    /// </summary>
    public static async Task InitializeIdentityModuleAsync(this IServiceProvider services)
    {
        var configuration = services.GetRequiredService<IConfiguration>();
        await using (var scope = services.CreateAsyncScope())
        {
            // The seeder, the user and application managers all use this scope's one context.
            scope.ServiceProvider.GetRequiredService<IdentityDbContext>().UseOwnerConnection(configuration);
            await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().RunAsync();
        }

        await DatabaseRoleSetup.GrantAsync(
            configuration, IdentityDbContext.Schema, TenantDeletionDatabase.Functions, ["audit_logs"], ["tenants", "AspNetUsers"],
            [TenantDeletionDatabase.Rights]);
    }
}
