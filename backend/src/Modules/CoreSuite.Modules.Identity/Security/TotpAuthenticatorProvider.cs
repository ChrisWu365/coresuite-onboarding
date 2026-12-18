using Microsoft.AspNetCore.Identity;

namespace CoreSuite.Modules.Identity.Security;

/// <summary>
/// Identity's authenticator token provider, replaced because the framework's accepts a code any number of times during its window
/// and keeps the key in plain text. This one accepts a code once (<see cref="AuthenticatorCodes.AcceptAsync"/>) and reads the key
/// through the user store, which decrypts it.
/// </summary>
public sealed class TotpAuthenticatorProvider(AuthenticatorCodes codes) : IUserTwoFactorTokenProvider<IdentityUser<Guid>>
{
    public async Task<bool> CanGenerateTwoFactorTokenAsync(UserManager<IdentityUser<Guid>> manager, IdentityUser<Guid> user) =>
        !string.IsNullOrEmpty(await manager.GetAuthenticatorKeyAsync(user));

    // The code lives on the phone: the server never makes one.
    public Task<string> GenerateAsync(string purpose, UserManager<IdentityUser<Guid>> manager, IdentityUser<Guid> user) => Task.FromResult(string.Empty);

    public async Task<bool> ValidateAsync(string purpose, string token, UserManager<IdentityUser<Guid>> manager, IdentityUser<Guid> user)
    {
        var key = await manager.GetAuthenticatorKeyAsync(user);
        return !string.IsNullOrEmpty(key) && codes.FindStep(key, token) is { } step && await codes.AcceptAsync(user.Id, step);
    }
}
