using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static CoreSuite.IntegrationTests.AccountKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The password rule (slice 32): 8 characters, not the email, not on the common list, no character types; existing passwords keep working.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class PasswordRuleTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-32.8")]
    public async Task The_reset_and_change_pages_state_the_rule_before_the_first_attempt()
    {
        var (email, _) = await CreateUserAsync(factory);
        using var browser = factory.CreateBrowser();
        using var asked = await PostForgotAsync(browser, email);
        var link = await WaitForResetLinkAsync(factory, email);
        Assert.Contains(Rule, await browser.GetStringAsync(link.PathAndQuery));

        using var current = factory.CreateBrowser();
        await OAuthFlow.SignInAsync(current, email, AccountSecurityTests.Password);
        Assert.Contains(Rule, await current.GetStringAsync("/account/change-password"));
    }

    [Fact]
    [Trait("AC", "AC-32.8")]
    public async Task A_refused_new_password_says_why_changes_nothing_and_leaves_the_link_usable()
    {
        var (email, _) = await CreateUserAsync(factory);
        using var browser = factory.CreateBrowser();
        using var asked = await PostForgotAsync(browser, email);
        var link = await WaitForResetLinkAsync(factory, email);
        var refusals = new (string Password, string Confirm, string Text)[]
        {
            ("short1!", "short1!", "Use at least 8 characters."),
            ("qwerty123456", "qwerty123456", "This password is too common"),
            ("PassWord1234", "PassWord1234", "This password is too common"),
            (email.ToUpperInvariant(), email.ToUpperInvariant(), "Your password cannot be your email address"),
            (NewPassword, NewPassword + "x", "The passwords do not match"),
        };

        foreach (var (password, confirm, text) in refusals)
        {
            using var response = await PostResetAsync(browser, link, password, confirm);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains(text, await response.Content.ReadAsStringAsync());
        }

        using var signIn = factory.CreateBrowser();
        await OAuthFlow.SignInAsync(signIn, email, AccountSecurityTests.Password);
        // Lower case letters only, longer than 8: no character type is required.
        using var accepted = await PostResetAsync(browser, link, NewPassword);
        Assert.Contains("Password changed", await accepted.Content.ReadAsStringAsync());
    }

    [Fact]
    [Trait("AC", "AC-32.8")]
    public async Task The_change_page_refuses_a_common_password_too()
    {
        var (email, _) = await CreateUserAsync(factory);
        using var current = factory.CreateBrowser();
        await OAuthFlow.SignInAsync(current, email, AccountSecurityTests.Password);

        using var response = await PostChangeAsync(current, AccountSecurityTests.Password, "qwerty123456");

        Assert.Contains("This password is too common", await response.Content.ReadAsStringAsync());
        using var stillOld = factory.CreateBrowser();
        await OAuthFlow.SignInAsync(stillOld, email, AccountSecurityTests.Password);
    }

    [Fact]
    [Trait("AC", "AC-32.9")]
    public async Task An_existing_password_that_breaks_the_rule_still_signs_in()
    {
        var email = $"weak-{Guid.NewGuid():N}@coresuite.test";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            var user = new IdentityUser<Guid> { UserName = email, Email = email, EmailConfirmed = true };
            // A hash written directly, as an account made before the rule would hold it.
            user.PasswordHash = users.PasswordHasher.HashPassword(user, "123");
            Assert.True((await users.CreateAsync(user)).Succeeded);
        }

        using var browser = factory.CreateBrowser();
        var tokens = await OAuthFlow.SignInAsync(browser, email, "123");

        Assert.NotEmpty(tokens.AccessToken);
    }

    [Theory]
    [Trait("AC", "AC-32.9")]
    [InlineData("short1!", "at least 8 characters")]
    [InlineData("qwerty123456", "too common")]
    public async Task A_new_installation_refuses_to_start_with_an_admin_password_that_breaks_the_rule(string password, string reason)
    {
        var database = $"setup_{Guid.NewGuid():N}";
        await using (var connection = new NpgsqlConnection(factory.OwnerConnectionString))
        {
            await connection.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {database}", connection);
            await create.ExecuteNonQueryAsync();
        }

        await using var host = factory.WithDatabase(database).WithWebHostBuilder(builder => builder.UseSetting("ADMIN_PASSWORD", password));

        var error = Assert.ThrowsAny<Exception>(() => host.CreateClient());

        Assert.Contains("Could not create the admin user", error.ToString());
        Assert.Contains(reason, error.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
