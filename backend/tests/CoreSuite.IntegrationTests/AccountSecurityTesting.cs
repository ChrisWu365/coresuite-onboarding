using CoreSuite.Modules.Identity.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>What the test host needs for the account pages and two-factor sign-in (slice 32), kept out of <see cref="ApiFactory"/>.</summary>
internal static class AccountSecurityTesting
{
    /// <summary>Limits far above what the suite sends from one address, and a clock the tests move for authenticator codes.</summary>
    public static void UseAccountSecurityTesting(this IWebHostBuilder builder, TestClock authenticatorClock)
    {
        // Every test signs in from one address; the account limits have their own tests with small values.
        builder.UseSetting("RateLimiting:SignInsPerMinute", "100000");
        builder.UseSetting("RateLimiting:ResetRequestsPerHour", "100000");
        builder.ConfigureTestServices(services => services.AddKeyedSingleton<TimeProvider>(AuthenticatorCodes.ClockKey, authenticatorClock));
    }
}
