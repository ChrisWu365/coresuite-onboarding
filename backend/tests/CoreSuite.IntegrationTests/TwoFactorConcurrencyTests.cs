using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.TwoFactorKit;

namespace CoreSuite.IntegrationTests;

/// <summary>A code, and a recovery code, is accepted once even when several requests present it at the same moment (slice 32).</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class TwoFactorConcurrencyTests(ApiFactory factory)
{
    private const int Requests = 16;

    /// <summary>Every request has its own scope and context and has read the user before any starts, so none can finish before another has begun.</summary>
    private async Task<bool[]> AtOnceAsync(string email, Func<UserManager<IdentityUser<Guid>>, IdentityUser<Guid>, Task<bool>> act)
    {
        using var start = new SemaphoreSlim(0);
        var ready = 0;
        var tasks = Enumerable.Range(0, Requests).Select(async _ =>
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            var user = (await users.FindByEmailAsync(email))!;
            Interlocked.Increment(ref ready);
            await start.WaitAsync();
            return await act(users, user);
        }).ToList();
        while (Volatile.Read(ref ready) < Requests)
        {
            await Task.Delay(10);
        }

        start.Release(Requests);
        return await Task.WhenAll(tasks);
    }

    [Fact]
    [Trait("AC", "AC-38.5")]
    public async Task One_authenticator_code_presented_by_many_requests_at_once_is_accepted_once()
    {
        var (email, _, _) = await CreateMemberAsync(factory);
        var code = await NextCodeAsync(factory, email);

        var results = await AtOnceAsync(email, (users, user) => users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, code));

        Assert.Equal(1, results.Count(accepted => accepted));
    }

    [Fact]
    [Trait("AC", "AC-38.6")]
    public async Task One_recovery_code_presented_by_many_requests_at_once_is_accepted_once()
    {
        var (email, _, codes) = await CreateMemberAsync(factory);

        var results = await AtOnceAsync(email, async (users, user) => (await users.RedeemTwoFactorRecoveryCodeAsync(user, codes[0])).Succeeded);

        Assert.Equal(1, results.Count(accepted => accepted));
        await using var scope = factory.Services.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        Assert.Equal(9, await manager.CountRecoveryCodesAsync((await manager.FindByEmailAsync(email))!));
    }

    [Fact]
    [Trait("AC", "AC-38.6")]
    public async Task Redeeming_a_code_keeps_the_others_and_unknown_codes_change_nothing()
    {
        var (email, _, codes) = await CreateMemberAsync(factory);
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        var user = (await users.FindByEmailAsync(email))!;

        Assert.False((await users.RedeemTwoFactorRecoveryCodeAsync(user, "00000000")).Succeeded);
        Assert.True((await users.RedeemTwoFactorRecoveryCodeAsync(user, codes[4])).Succeeded);
        Assert.True((await users.RedeemTwoFactorRecoveryCodeAsync(user, codes[0])).Succeeded);

        Assert.Equal(8, await users.CountRecoveryCodesAsync(user));
        foreach (var code in codes.Where((_, index) => index is not (0 or 4)))
        {
            Assert.True((await users.RedeemTwoFactorRecoveryCodeAsync(user, code)).Succeeded);
        }

        Assert.Equal(0, await users.CountRecoveryCodesAsync(user));
    }
}
