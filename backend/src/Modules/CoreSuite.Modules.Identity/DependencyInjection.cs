using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.Modules.Identity;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services)
    {
        services.AddDbContext<IdentityDbContext>((provider, options) =>
        {
            // Read lazily: the build-time OpenAPI export boots the app without a connection string.
            var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString("Default");
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", IdentityDbContext.Schema));
            options.UseOpenIddict<Guid>();
        });

        services.AddIdentity<IdentityUser<Guid>, IdentityRole<Guid>>(options => options.User.RequireUniqueEmail = true)
            .AddEntityFrameworkStores<IdentityDbContext>();

        // The Identity cookie only carries the user from the login page to /connect/authorize.
        services.ConfigureApplicationCookie(options => options.LoginPath = "/account/login");

        services.AddOpenIddict().AddCore(options =>
            options.UseEntityFrameworkCore().UseDbContext<IdentityDbContext>().ReplaceDefaultEntities<Guid>());

        services.AddScoped<TokenPrincipalFactory>();
        services.AddScoped<IdentitySeeder>();
        return services;
    }

    /// <summary>Applies pending migrations and seeds the Admin role, the admin user and the SPA client.</summary>
    public static async Task InitializeIdentityModuleAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().RunAsync();
    }
}
