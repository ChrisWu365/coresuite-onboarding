using System.Security.Cryptography;
using System.Text.Json;
using CoreSuite.Api.Auth;

namespace CoreSuite.UnitTests;

/// <summary>The startup check of the data encryption key (run by Program before anything touches data).</summary>
public class DataEncryptionSetupTests
{
    private const string Context = "hr.candidates.email|0198c1d2-0000-7000-8000-000000000001";

    [Fact]
    public void The_development_key_is_refused_outside_Development()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => DataEncryptionSetup.CreateProtector(DataEncryptionSetup.DevelopmentKey, isDevelopment: false));

        Assert.Contains("App:DataEncryptionKey", exception.Message);
        Assert.Contains("development", exception.Message, StringComparison.OrdinalIgnoreCase);
        // The message must not repeat the key.
        Assert.DoesNotContain(DataEncryptionSetup.DevelopmentKey, exception.Message);
    }

    [Theory]
    [InlineData("  ZGV2LW9ubHkta2V5LW5vdC1mb3ItcHJvZHVjdGlvbiE=  ")]
    [InlineData("ZGV2LW9ubHkta2V5LW5v\ndC1mb3ItcHJvZHVjdGlvbiE=")]
    public void The_development_key_is_recognised_by_its_bytes_not_by_its_spelling(string configured)
    {
        Assert.Throws<InvalidOperationException>(() => DataEncryptionSetup.CreateProtector(configured, isDevelopment: false));
    }

    [Fact]
    public void The_development_key_is_accepted_in_Development()
    {
        var protector = DataEncryptionSetup.CreateProtector(DataEncryptionSetup.DevelopmentKey, isDevelopment: true);

        Assert.Equal("secret", protector.Unprotect(protector.Protect("secret", Context), Context));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Any_other_valid_key_is_accepted_in_every_environment(bool isDevelopment)
    {
        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

        var protector = DataEncryptionSetup.CreateProtector(key, isDevelopment);

        Assert.Equal("secret", protector.Unprotect(protector.Protect("secret", Context), Context));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", false)]
    [InlineData("not-base64!", false)]
    [InlineData("AAAA", true)]
    [Trait("AC", "AC-63.11")]
    public void A_missing_or_malformed_key_still_stops_startup(string? configured, bool isDevelopment)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => DataEncryptionSetup.CreateProtector(configured, isDevelopment));

        Assert.Contains("App:DataEncryptionKey", exception.Message);
    }

    [Fact]
    public void The_refused_key_is_the_one_committed_in_appsettings_Development()
    {
        // The settings file of the API is copied next to the test assembly; if the committed key ever changes,
        // the check above must change with it.
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.Development.json");
        using var settings = JsonDocument.Parse(File.ReadAllText(path));

        var committed = settings.RootElement.GetProperty("App").GetProperty("DataEncryptionKey").GetString();

        Assert.Equal(DataEncryptionSetup.DevelopmentKey, committed);
    }
}
