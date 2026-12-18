using System.Security.Cryptography;
using System.Text;
using CoreSuite.Modules.Identity;
using CoreSuite.Modules.Identity.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.AccountKit;

namespace CoreSuite.IntegrationTests;

/// <summary>How recovery codes are kept (AC-38.12): hashed with a key and bound to the user, so a copy of the database yields no code.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class RecoveryCodeStorageTests(ApiFactory factory)
{
    private const string Code = "abcde-12345";

    private async Task<string> StoreAsync(string email)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<ProtectedUserStore>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        var user = (await users.FindByEmailAsync(email))!;
        await store.ReplaceCodesAsync(user, [Code], CancellationToken.None);
        Assert.True((await users.UpdateAsync(user)).Succeeded);

        await using var reading = factory.Services.CreateAsyncScope();
        var db = reading.ServiceProvider.GetRequiredService<IdentityDbContext>();
        return await db.UserTokens.Where(token => token.UserId == user.Id && token.Name == "RecoveryCodes").Select(token => token.Value!).SingleAsync();
    }

    [Fact]
    [Trait("AC", "AC-38.12")]
    public async Task A_stored_recovery_code_is_not_the_plain_sha256_of_the_code_and_differs_for_every_user()
    {
        var (first, _) = await CreateUserAsync(factory);
        var (second, _) = await CreateUserAsync(factory);

        var storedFirst = await StoreAsync(first);
        var storedSecond = await StoreAsync(second);

        // What a thief with a copy of the database could precompute from the code alone.
        var plain = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("abcde12345")));
        Assert.NotEqual(plain, storedFirst);
        Assert.NotEqual(plain, storedSecond);
        Assert.NotEqual(storedFirst, storedSecond);
    }

    [Fact]
    [Trait("AC", "AC-38.5")]
    public async Task A_stored_recovery_code_is_still_redeemed_once_in_any_spelling()
    {
        var (email, _) = await CreateUserAsync(factory);
        await StoreAsync(email);
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        var user = (await users.FindByEmailAsync(email))!;

        Assert.True((await users.RedeemTwoFactorRecoveryCodeAsync(user, "ABCDE 12345")).Succeeded);
        Assert.False((await users.RedeemTwoFactorRecoveryCodeAsync(user, Code)).Succeeded);
    }
}
