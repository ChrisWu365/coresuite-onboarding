using CoreSuite.SharedKernel;

namespace CoreSuite.Api.Auth;

/// <summary>Builds the protector of personal information from the <c>App:DataEncryptionKey</c> setting.</summary>
public static class DataEncryptionSetup
{
    /// <summary>
    /// The key committed in <c>appsettings.Development.json</c>. It is public knowledge, so it may only ever
    /// protect throwaway development data.
    /// </summary>
    public const string DevelopmentKey = "ZGV2LW9ubHkta2V5LW5vdC1mb3ItcHJvZHVjdGlvbiE=";

    /// <summary>
    /// Fails for a missing or malformed key in every environment and, outside Development, for the committed
    /// development key: copying it into a real deployment would "encrypt" personal data with a key anyone can
    /// read in the repository.
    /// </summary>
    public static AesGcmFieldProtector CreateProtector(string? configuredKey, bool isDevelopment)
    {
        var protector = AesGcmFieldProtector.FromBase64Key(configuredKey);

        // Compared as bytes: the same key written with other whitespace is still the same key.
        if (!isDevelopment && protector.UsesKey(Convert.FromBase64String(DevelopmentKey)))
        {
            throw new InvalidOperationException(
                "App:DataEncryptionKey (env App__DataEncryptionKey) is the development key from appsettings.Development.json, "
                + "which is public. Generate a key for this environment, for example with `openssl rand -base64 32`.");
        }

        return protector;
    }
}
