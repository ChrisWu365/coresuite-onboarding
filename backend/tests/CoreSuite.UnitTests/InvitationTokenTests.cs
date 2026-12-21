using System.Security.Cryptography;
using System.Text;
using CoreSuite.Modules.Identity.Members;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

public class InvitationTokenTests
{
    [Fact]
    [Trait("AC", "AC-33.1")]
    public void A_token_is_32_random_bytes_in_base64url_and_its_hash_is_the_lower_case_hex_sha256()
    {
        var first = LinkToken.Generate();
        var second = LinkToken.Generate();

        Assert.NotEqual(first, second);
        Assert.Equal(43, first.Length);
        Assert.Matches("^[A-Za-z0-9_-]+$", first);
        var hash = LinkToken.Hash(first);
        Assert.Equal(TenantInvitation.TokenHashLength, hash.Length);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(first))), hash);
        Assert.DoesNotContain(first, hash, StringComparison.Ordinal);
    }
}
