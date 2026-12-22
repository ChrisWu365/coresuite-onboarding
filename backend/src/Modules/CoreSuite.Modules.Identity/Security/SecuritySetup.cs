using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CoreSuite.Modules.Identity.Security;

public static class SecuritySetup
{
    /// <summary>Registers what the account pages need: the password rules, reset links, the session check and the email queue (slice 32).</summary>
    public static IServiceCollection AddAccountSecurity(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IPasswordValidator<IdentityUser<Guid>>, AccountPasswordValidator>();
        services.AddScoped<AccountAudit>();
        services.AddScoped<TokenRevoker>();

        // The user store that encrypts the authenticator key and hashes recovery codes replaces the framework's (AC-38.12). The concrete
        // type is registered too, so the account pages can set a key the user has just proved with a code.
        services.AddScoped<ProtectedUserStore>();
        services.Replace(ServiceDescriptor.Scoped<IUserStore<IdentityUser<Guid>>>(provider => provider.GetRequiredService<ProtectedUserStore>()));
        services.AddScoped<AuthenticatorCodes>();
        services.TryAddKeyedSingleton<TimeProvider>(AuthenticatorCodes.ClockKey, (provider, _) => provider.GetRequiredService<TimeProvider>());
        services.AddSingleton<ResetEmailThrottle>();
        services.AddSingleton<AccountEmailChannel>();
        services.AddHostedService<AccountEmailWorker>();

        // A reset link works for one hour (AC-32.4); once is the security stamp's doing: a changed password changes the stamp.
        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(1));

        // The framework re-checks the sign-in cookie against the stamp only every 30 minutes by default. At zero, every request that
        // uses the cookie checks it, so a cookie from before a password change gets no authorization code at any moment (AC-32.15).
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);

        // "Trust this browser for 30 days" (AC-38.7): Identity's own cookie, for a fixed 30 days. It carries the security stamp, so a
        // password change, a reset, a move or the reset script ends it. The password step's half-way cookie lasts long enough to set
        // up a phone (the key field is good for 10 minutes), not the 5 minutes of the default.
        services.Configure<CookieAuthenticationOptions>(IdentityConstants.TwoFactorRememberMeScheme, options =>
        {
            options.ExpireTimeSpan = TimeSpan.FromDays(30);
            options.SlidingExpiration = false;
        });
        services.Configure<CookieAuthenticationOptions>(IdentityConstants.TwoFactorUserIdScheme, options => options.ExpireTimeSpan = TimeSpan.FromMinutes(15));
        return services;
    }
}
