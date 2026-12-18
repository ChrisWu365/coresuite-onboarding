using CoreSuite.Modules.Identity.Security;
using Microsoft.AspNetCore.Identity;

namespace CoreSuite.UnitTests;

/// <summary>The password rules beyond length (AC-32.8): the account's email and the shipped common-password list.</summary>
public class AccountPasswordTests
{
    private static readonly IdentityUser<Guid> User = new() { UserName = "Alex@Harbour.example", Email = "Alex@Harbour.example" };

    private static async Task<IdentityResult> ValidateAsync(string? password) =>
        await new AccountPasswordValidator().ValidateAsync(null!, User, password);

    [Theory]
    [Trait("AC", "AC-32.8")]
    [InlineData("alex@harbour.example")]
    [InlineData("ALEX@HARBOUR.EXAMPLE")]
    public async Task The_email_address_is_refused_whatever_its_case(string password)
    {
        var result = await ValidateAsync(password);

        Assert.Equal(AccountPasswordValidator.IsEmailCode, Assert.Single(result.Errors).Code);
    }

    [Theory]
    [Trait("AC", "AC-32.8")]
    [InlineData("password1234")]
    [InlineData("Password1234")]
    [InlineData("QWERTY123456")]
    public async Task A_common_password_is_refused_whatever_its_case(string password)
    {
        var result = await ValidateAsync(password);

        Assert.Equal(AccountPasswordValidator.TooCommonCode, Assert.Single(result.Errors).Code);
    }

    [Theory]
    [Trait("AC", "AC-32.8")]
    [InlineData("plain-lowercase-phrase")]
    [InlineData("abcdefgh-not-listed")]
    public async Task A_long_password_of_one_character_type_that_is_not_listed_is_accepted(string password)
    {
        Assert.True((await ValidateAsync(password)).Succeeded);
    }

    [Fact]
    [Trait("AC", "AC-32.8")]
    public void The_shipped_list_holds_only_lower_case_entries_of_eight_characters_or_more()
    {
        Assert.True(CommonPasswords.Count > 10_000);
        var entries = typeof(CommonPasswords).Assembly
            .GetManifestResourceStream("CoreSuite.Modules.Identity.Security.common-passwords.txt")!;
        using var reader = new StreamReader(entries);
        var lines = reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);

        Assert.All(lines, line =>
        {
            Assert.True(line.Length >= 8, $"Entry '{line}' is shorter than 8 characters.");
            Assert.Equal(line.ToLowerInvariant(), line);
        });
        Assert.Equal(lines.Length, lines.Distinct().Count());
    }

    [Fact]
    [Trait("AC", "AC-32.8")]
    public void The_licence_notice_ships_with_the_list()
    {
        using var notice = typeof(CommonPasswords).Assembly
            .GetManifestResourceStream("CoreSuite.Modules.Identity.Security.common-passwords.NOTICE.txt");

        Assert.NotNull(notice);
        Assert.Contains("MIT", new StreamReader(notice).ReadToEnd());
    }
}
