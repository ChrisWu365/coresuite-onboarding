using System.Reflection;
using System.Security.Cryptography.X509Certificates;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.DataProtection;
using OpenIddict.Validation.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace CoreSuite.Api.Auth;

public static class AuthSetup
{
    /// <summary>
    /// True while the build-time OpenAPI export (GetDocument.Insider) boots the app. There is no database and
    /// no keys volume at build time, so startup migrations, seeding and key persistence are skipped.
    /// </summary>
    public static bool IsOpenApiBuild { get; } =
        Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";

    public static void AddCoreSuiteAuth(this WebApplicationBuilder builder)
    {
        var keysPath = Path.GetFullPath(builder.Configuration["App:KeysPath"] ?? "keys", builder.Environment.ContentRootPath);
        var isDevelopment = builder.Environment.IsDevelopment();

        if (!IsOpenApiBuild)
        {
            // Protects the login cookie and antiforgery tokens; must survive container restarts.
            builder.Services.AddDataProtection()
                .SetApplicationName("CoreSuite")
                .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(keysPath, "data-protection")));
        }

        builder.Services.AddOpenIddict()
            .AddServer(options =>
            {
                options.SetAuthorizationEndpointUris("connect/authorize")
                    .SetTokenEndpointUris("connect/token")
                    .SetEndSessionEndpointUris("connect/logout");

                options.AllowAuthorizationCodeFlow().AllowRefreshTokenFlow().RequireProofKeyForCodeExchange();
                // "roles" grants nothing and puts no claim in any token. It stays registered only so that sessions and open tabs from
                // before slice 31 (they ask for it at sign-in and on every refresh; refresh tokens live 14 days) are not refused with
                // invalid_scope. Slice 32 removes it.
                options.RegisterScopes(Scopes.Profile, Scopes.Roles, Scopes.OfflineAccess);
                options.SetAccessTokenLifetime(TimeSpan.FromMinutes(15)).SetRefreshTokenLifetime(TimeSpan.FromDays(14));

                if (IsOpenApiBuild)
                {
                    options.AddEphemeralSigningKey().AddEphemeralEncryptionKey();
                }
                else if (isDevelopment)
                {
                    options.AddDevelopmentSigningCertificate().AddDevelopmentEncryptionCertificate();
                }
                else
                {
                    options.AddSigningCertificate(KeyMaterial.LoadOrCreate(keysPath, "signing", X509KeyUsageFlags.DigitalSignature));
                    options.AddEncryptionCertificate(KeyMaterial.LoadOrCreate(keysPath, "encryption", X509KeyUsageFlags.KeyEncipherment));
                }

                var aspNetCore = options.UseAspNetCore()
                    .EnableAuthorizationEndpointPassthrough()
                    .EnableTokenEndpointPassthrough()
                    .EnableEndSessionEndpointPassthrough();
                if (isDevelopment)
                {
                    // Local development runs on plain http://localhost; production is always behind Caddy TLS.
                    aspNetCore.DisableTransportSecurityRequirement();
                }
            })
            .AddValidation(options =>
            {
                options.UseLocalServer();
                options.UseAspNetCore();
            });

        // Pinned to bearer tokens: the Identity login cookie must never authorize an API call. Any signed-in user passes; permissions are checked per endpoint (slice 31).
        builder.Services.AddAuthorizationBuilder().AddPolicy(AdminControllerBase.PolicyName, policy => policy
            .AddAuthenticationSchemes(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser());

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();

        builder.Services.AddScoped<TokenRevoker>();
        builder.Services.AddScoped<AccountPasswords>();
        builder.Services.AddScoped<AccountTwoFactor>();
        builder.Services.AddScoped<SetupKeys>();
        builder.AddCoreSuiteForwardedHeaders();
    }
}
