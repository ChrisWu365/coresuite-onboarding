using System.Security.Cryptography;
using System.Text;
using CoreSuite.SharedKernel.Database;

namespace CoreSuite.UnitTests;

/// <summary>The verifier PostgreSQL stores for the application role's password (AC-30.14).</summary>
public class ScramSha256Tests
{
    private static readonly byte[] Salt = Convert.FromBase64String("W22ZaJ0SNY7soEsUEjb6gQ==");

    // RFC 5802 section 2.2 "Hi", written out with HMAC only (no Rfc2898DeriveBytes), so it is an independent computation.
    private static byte[] Hi(byte[] password, byte[] salt, int iterations)
    {
        var u = HMACSHA256.HashData(password, salt.Concat(new byte[] { 0, 0, 0, 1 }).ToArray());
        var result = (byte[])u.Clone();
        for (var i = 1; i < iterations; i++)
        {
            u = HMACSHA256.HashData(password, u);
            for (var j = 0; j < result.Length; j++)
            {
                result[j] ^= u[j];
            }
        }

        return result;
    }

    [Fact]
    [Trait("AC", "AC-30.14")]
    public void The_verifier_has_the_PostgreSQL_format_and_matches_an_independent_computation()
    {
        var salted = Hi(Encoding.UTF8.GetBytes("pencil"), Salt, 100_000);
        var storedKey = SHA256.HashData(HMACSHA256.HashData(salted, Encoding.ASCII.GetBytes("Client Key")));
        var serverKey = HMACSHA256.HashData(salted, Encoding.ASCII.GetBytes("Server Key"));

        var verifier = ScramSha256.Verifier("pencil", Salt);

        Assert.Equal($"SCRAM-SHA-256$100000:{Convert.ToBase64String(Salt)}${Convert.ToBase64String(storedKey)}:{Convert.ToBase64String(serverKey)}", verifier);
        Assert.Matches(@"^SCRAM-SHA-256\$100000:[A-Za-z0-9+/=]+\$[A-Za-z0-9+/=]+:[A-Za-z0-9+/=]+$", verifier);
    }

    [Fact]
    [Trait("AC", "AC-30.14")]
    public void A_new_verifier_gets_a_new_salt()
    {
        Assert.NotEqual(ScramSha256.Verifier("pencil"), ScramSha256.Verifier("pencil"));
    }

    // Npgsql normalises the password with NFKC before it derives its proof, so the verifier must be made from the normalised form.
    [Theory]
    [Trait("AC", "AC-30.14")]
    [InlineData("Pw1ＡＢＣ", "Pw1ABC")]
    [InlineData("Pw1x²", "Pw1x2")]
    [InlineData("Pw1é", "Pw1é")]
    [InlineData("Pw1 x", "Pw1 x")]
    public void The_password_is_normalised_with_NFKC_like_the_client_does(string typed, string normalised)
    {
        Assert.Equal(ScramSha256.Verifier(normalised, Salt), ScramSha256.Verifier(typed, Salt));
    }
}
