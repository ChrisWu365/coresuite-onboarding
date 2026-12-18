using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using CoreSuite.Modules.Identity.Security;

namespace CoreSuite.Api.Auth;

/// <summary>
/// The authenticator key being set up or moved. It is made here, shown once as a QR code and as text, and travels in a hidden form
/// field that only this server can read, that names its user and that stops working after 10 minutes. It is stored only after the
/// user enters a correct code made from it, so a key nobody confirmed never reaches the database (AC-38.1).
/// </summary>
public sealed class SetupKeys(IDataProtectionProvider provider, UserManager<IdentityUser<Guid>> users)
{
    /// <summary>For a member without the second step (first set-up).</summary>
    public const string SetupPurpose = "CoreSuite.TwoFactor.Setup";

    /// <summary>For a move; sealed only after the password and a current code were checked, so the field itself is the proof.</summary>
    public const string MovePurpose = "CoreSuite.TwoFactor.Move";

    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    public string NewKey() => users.GenerateNewAuthenticatorKey();

    public string Seal(string purpose, Guid userId, string key) => Protector(purpose).Protect($"{userId}|{key}", Lifetime);

    /// <summary>The key inside the field, or <c>null</c> when it has expired, was made for another purpose or user, or was altered.</summary>
    public string? Open(string purpose, Guid userId, string? sealedKey)
    {
        if (string.IsNullOrEmpty(sealedKey))
        {
            return null;
        }

        try
        {
            var plain = Protector(purpose).Unprotect(sealedKey);
            var prefix = $"{userId}|";
            return plain.StartsWith(prefix, StringComparison.Ordinal) && Totp.DecodeBase32(plain[prefix.Length..]) is not null ? plain[prefix.Length..] : null;
        }
        catch (CryptographicException)
        {
            // Expired, altered or sealed for something else: all the same to the page, which starts a new key.
            return null;
        }
    }

    /// <summary>The key in groups of four, easier to type and to read out.</summary>
    public static string Group(string key) => string.Join(' ', key.Chunk(4).Select(group => new string(group)));

    public static string OtpAuthUri(string email, string key) =>
        $"otpauth://totp/CoreSuite:{Uri.EscapeDataString(email)}?secret={key}&issuer=CoreSuite";

    private ITimeLimitedDataProtector Protector(string purpose) => provider.CreateProtector(purpose).ToTimeLimitedDataProtector();
}
