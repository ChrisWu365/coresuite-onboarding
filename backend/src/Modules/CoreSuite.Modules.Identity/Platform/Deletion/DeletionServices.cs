using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CoreSuite.Modules.Identity.Platform.Deletion;

internal static class DeletionServices
{
    /// <summary>The list outside the database, the steps of a deletion and the worker that runs them (slice 60).</summary>
    public static void AddCompanyDeletion(this IServiceCollection services)
    {
        services.AddSingleton(provider => new DeletedCompanyList(Path.GetFullPath(
            provider.GetRequiredService<IConfiguration>()[DeletedCompanyList.Setting] ?? DeletedCompanyList.DefaultPath,
            provider.GetRequiredService<IHostEnvironment>().ContentRootPath)));
        services.AddScoped<CompanyDeletion>();
        services.AddScoped<DeletionCompletion>();
        services.AddScoped<DeletionReminder>();
        services.AddSingleton<TenantDeletionRounds>();
        services.AddHostedService<TenantDeletionWorker>();
    }
}
