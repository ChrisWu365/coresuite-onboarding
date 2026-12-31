using System.Net;
using System.Text;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.UnitTests;

/// <summary>Where the real sender posts to: Resend for every key, the mailbox of the browser test stack for its one fixed key.</summary>
public class ResendTestMailboxTests
{
    private const string From = "hr@example.com";

    private sealed class FakeHandler : HttpMessageHandler
    {
        public List<Uri> Addresses { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Addresses.Add(request.RequestUri!);
            var id = $$"""{"id":"{{Guid.NewGuid()}}"}""";
            var body = request.RequestUri!.AbsolutePath.EndsWith("/batch", StringComparison.Ordinal) ? $$"""{"data":[{{id}}]}""" : id;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    private static async Task<List<string>> AddressesUsedAsync(ResendSettings settings)
    {
        using var handler = new FakeHandler();
        var services = new ServiceCollection();
        services.AddResendEmail(settings).ConfigurePrimaryHttpMessageHandler(() => handler);
        await using var provider = services.BuildServiceProvider();
        var sender = provider.GetRequiredService<IEmailSender>();
        await sender.SendAsync("Test", "jo@example.com", "s", "b", CancellationToken.None);
        await sender.SendBatchAsync([new BatchEmail("Test", "jo@example.com", "s", "b")], CancellationToken.None);
        return [.. handler.Addresses.Select(address => address.ToString())];
    }

    [Fact]
    [Trait("AC", "AC-64.6")]
    public async Task AC_64_6_The_test_key_sends_to_the_mailbox_of_the_test_stack()
    {
        var addresses = await AddressesUsedAsync(new ResendSettings(ResendSettings.TestMailboxKey, From));

        Assert.Equal(["http://mailbox:8025/emails", "http://mailbox:8025/emails/batch"], addresses);
    }

    [Theory]
    [InlineData("re_test_key_123")]
    [InlineData(ResendSettings.TestMailboxKey + "1")]
    [InlineData("re_" + ResendSettings.TestMailboxKey)]
    [Trait("AC", "AC-64.6")]
    public async Task AC_64_6_Any_other_key_sends_to_Resend(string key)
    {
        var addresses = await AddressesUsedAsync(new ResendSettings(key, From));

        Assert.Equal(["https://api.resend.com/emails", "https://api.resend.com/emails/batch"], addresses);
    }

    [Fact]
    [Trait("AC", "AC-64.6")]
    public async Task AC_64_6_No_setting_moves_a_real_key_to_another_address()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Resend:ApiKey"] = "re_test_key_123",
            ["Resend:From"] = From,
            ["Resend:ApiUrl"] = "https://elsewhere.example.com",
            ["Resend:BaseUrl"] = "https://elsewhere.example.com",
        }).Build();

        var addresses = await AddressesUsedAsync(ResendSettings.FromConfiguration(configuration));

        Assert.All(addresses, address => Assert.StartsWith("https://api.resend.com/", address, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("", "off")]
    [InlineData("re_test_key_123", "on")]
    [InlineData(ResendSettings.TestMailboxKey, "test mailbox")]
    [Trait("AC", "AC-64.7")]
    public void AC_64_7_The_state_names_the_test_mailbox_and_never_the_key(string key, string state)
    {
        Assert.Equal(state, new ResendSettings(key, From).State);
    }
}
