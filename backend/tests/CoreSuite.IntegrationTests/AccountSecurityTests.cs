using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>Lockout after repeated wrong passwords, and refresh tokens of users who may no longer sign in.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class AccountSecurityTests(ApiFactory factory)
{
    internal const string Password = "Aa1!Sup3r-secret";

    internal async Task<string> CreateUserAsync()
    {
        var email = $"user-{Guid.NewGuid():N}@coresuite.test";
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        var created = await users.CreateAsync(new IdentityUser<Guid> { UserName = email, Email = email, EmailConfirmed = true }, Password);
        Assert.True(created.Succeeded);
        return email;
    }

    private static async Task<HttpResponseMessage> LoginAsync(HttpClient browser, string email, string password)
    {
        return await OAuthFlow.PostLoginAsync(browser, new Uri("/account/login", UriKind.Relative), email, password);
    }

    [Fact]
    [Trait("AC", "AC-01.35")]
    public async Task Five_wrong_passwords_lock_the_account_even_for_the_correct_one()
    {
        var email = await CreateUserAsync();
        using var browser = factory.CreateBrowser();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var wrong = await LoginAsync(browser, email, "Wrong-Password1!");
            Assert.Equal(HttpStatusCode.OK, wrong.StatusCode);
        }

        using var correct = await LoginAsync(browser, email, Password);

        // The login page is shown again instead of a redirect: no cookie, so no authorization code.
        Assert.Equal(HttpStatusCode.OK, correct.StatusCode);
        Assert.Contains("Invalid email or password.", await correct.Content.ReadAsStringAsync());
    }

    [Fact]
    [Trait("AC", "AC-01.35")]
    public async Task Four_wrong_passwords_do_not_lock_the_account()
    {
        var email = await CreateUserAsync();
        using var browser = factory.CreateBrowser();
        for (var attempt = 0; attempt < 4; attempt++)
        {
            using var wrong = await LoginAsync(browser, email, "Wrong-Password1!");
            Assert.Equal(HttpStatusCode.OK, wrong.StatusCode);
        }

        using var correct = await LoginAsync(browser, email, Password);

        Assert.Equal(HttpStatusCode.Redirect, correct.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-01.35")]
    public async Task A_refresh_token_of_a_locked_out_user_gives_invalid_grant()
    {
        var email = await CreateUserAsync();
        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, email, Password);
        await ChangeUserAsync(email, (users, user) => users.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddMinutes(5)));

        using var response = await SignOutKit.RefreshAsync(browser, tokens);

        await SignOutKit.AssertInvalidGrantAsync(response);
    }

    [Fact]
    [Trait("AC", "AC-01.35")]
    public async Task A_refresh_token_of_a_deleted_user_gives_invalid_grant()
    {
        var email = await CreateUserAsync();
        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, email, Password);
        // Only the owner of the database may delete an account since slice 60.
        await factory.OwnerExecuteAsync($"DELETE FROM identity.\"AspNetUsers\" WHERE \"NormalizedEmail\" = '{email.ToUpperInvariant()}'");

        using var response = await SignOutKit.RefreshAsync(browser, tokens);

        await SignOutKit.AssertInvalidGrantAsync(response);
    }

    private async Task ChangeUserAsync(string email, Func<UserManager<IdentityUser<Guid>>, IdentityUser<Guid>, Task<IdentityResult>> change)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
        Assert.True((await change(users, (await users.FindByEmailAsync(email))!)).Succeeded);
    }
}
