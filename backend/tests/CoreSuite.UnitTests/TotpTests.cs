using System.Text;
using CoreSuite.Modules.Identity.Security;

namespace CoreSuite.UnitTests;

/// <summary>RFC 6238 one-time passwords: the codes of the RFC itself and the window around a step (slice 32).</summary>
public class TotpTests
{
    // RFC 6238 appendix B, SHA-1, secret "12345678901234567890". The RFC lists 8 digits; this application shows the last 6.
    private static readonly byte[] RfcKey = Encoding.ASCII.GetBytes("12345678901234567890");

    private const string RfcKeyBase32 = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";

    [Theory]
    [Trait("AC", "AC-38.4")]
    [InlineData(59L, "287082")]
    [InlineData(1111111109L, "081804")]
    [InlineData(1111111111L, "050471")]
    [InlineData(1234567890L, "005924")]
    [InlineData(2000000000L, "279037")]
    [InlineData(20000000000L, "353130")]
    public void The_codes_are_those_of_the_RFC_test_vectors(long unixSeconds, string expected)
    {
        var step = Totp.StepOf(DateTimeOffset.FromUnixTimeSeconds(unixSeconds));

        Assert.Equal(expected, Totp.Code(RfcKey, step));
    }

    [Fact]
    [Trait("AC", "AC-38.5")]
    public void A_step_is_thirty_seconds_long()
    {
        var start = DateTimeOffset.FromUnixTimeSeconds(1_700_000_010);

        // 1,700,000,010 is the first second of a step.
        Assert.Equal(Totp.StepOf(start), Totp.StepOf(start.AddSeconds(29)));
        Assert.Equal(Totp.StepOf(start) + 1, Totp.StepOf(start.AddSeconds(30)));
        Assert.Equal(Totp.StepOf(start) - 1, Totp.StepOf(start.AddSeconds(-1)));
    }

    [Fact]
    [Trait("AC", "AC-38.12")]
    public void A_base32_key_decodes_to_its_bytes_and_a_bad_one_to_nothing()
    {
        Assert.Equal(RfcKey, Totp.DecodeBase32(RfcKeyBase32));
        Assert.Null(Totp.DecodeBase32("GEZDGNB1"));
        Assert.Null(Totp.DecodeBase32("gezdgnbv"));
        Assert.Null(Totp.DecodeBase32(string.Empty));
    }

    [Theory]
    [Trait("AC", "AC-38.5")]
    [InlineData(-1, true)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(-2, false)]
    [InlineData(2, false)]
    public void Only_the_step_before_this_one_and_the_step_after_are_accepted(int offset, bool accepted)
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_700_000_000);
        var step = Totp.StepOf(now);
        var code = Totp.Code(RfcKey, step + offset);

        var found = Totp.FindStep(RfcKeyBase32, code, now);

        Assert.Equal(accepted ? step + offset : null, found);
    }

    [Theory]
    [Trait("AC", "AC-38.5")]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12345a")]
    [InlineData("+23456")]
    public void A_code_that_is_not_six_digits_is_never_accepted(string code)
    {
        Assert.Null(Totp.FindStep(RfcKeyBase32, code, DateTimeOffset.FromUnixTimeSeconds(59)));
    }

    [Fact]
    [Trait("AC", "AC-38.5")]
    public void Spaces_and_dashes_typed_inside_a_code_are_ignored_and_a_broken_key_accepts_nothing()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(59);
        var code = Totp.Code(RfcKey, Totp.StepOf(now));

        Assert.NotNull(Totp.FindStep(RfcKeyBase32, $"{code[..3]} {code[3..]}", now));
        Assert.NotNull(Totp.FindStep(RfcKeyBase32, $"{code[..3]}-{code[3..]}", now));
        Assert.Null(Totp.FindStep("not a key", code, now));
    }
}
