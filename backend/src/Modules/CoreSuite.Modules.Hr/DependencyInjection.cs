using CoreSuite.Modules.Hr.Features.Sites.CreateSite;
using CoreSuite.Modules.Hr.Features.Sites.GetSite;
using CoreSuite.Modules.Hr.Features.Sites.ListSites;
using CoreSuite.Modules.Hr.Features.Sites.SetSiteActive;
using CoreSuite.Modules.Hr.Features.Sites.UpdateSite;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.Modules.Hr;

public static class DependencyInjection
{
    public static IServiceCollection AddHrModule(this IServiceCollection services)
    {
        services.AddScoped<AuditInterceptor>();
        services.AddDbContext<HrDbContext>((provider, options) =>
        {
            // Read lazily: the build-time OpenAPI export boots the app without a connection string.
            var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString("Default");
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", HrDbContext.Schema));
            options.AddInterceptors(provider.GetRequiredService<AuditInterceptor>());
        });

        // Site slices. Validators are found by ValidateRequestAttribute through IValidator<TRequest>.
        services.AddSingleton<IValidator<CreateSiteRequest>, CreateSiteValidator>();
        services.AddSingleton<IValidator<UpdateSiteRequest>, UpdateSiteValidator>();
        services.AddScoped<ListSitesHandler>();
        services.AddScoped<GetSiteHandler>();
        services.AddScoped<CreateSiteHandler>();
        services.AddScoped<UpdateSiteHandler>();
        services.AddScoped<SetSiteActiveHandler>();

        return services;
    }

    /// <summary>Applies pending migrations of the <c>hr</c> schema (which also seed the document types).</summary>
    public static async Task InitializeHrModuleAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<HrDbContext>().Database.MigrateAsync();
    }
}
