using System.Security.Cryptography;
using System.Text;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.WebUtilities;
using static CoreSuite.UnitTests.CandidateTransitionTests;
using static CoreSuite.UnitTests.CandidateTransitionKit;

namespace CoreSuite.UnitTests;

public class CandidateTokenTests
{
    [Fact]
    public void The_token_is_32_random_bytes_in_base64url_and_only_its_hash_is_kept()
    {
        var (candidate, token) = Candidate.Create("Jane Doe", "jane@example.com", "Site Manager", Now);

        Assert.Equal(32, WebEncoders.Base64UrlDecode(token).Length);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", token);
        Assert.Matches("^[0-9a-f]{64}$", candidate.TokenHash);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token))), candidate.TokenHash);
        Assert.Equal(candidate.TokenHash, CandidateToken.Hash(token));

        // No property of the entity carries the token itself.
        var values = typeof(Candidate).GetProperties().Select(property => property.GetValue(candidate)).OfType<string>();
        Assert.DoesNotContain(token, values);
    }

    [Fact]
    public void Every_token_is_different()
    {
        var tokens = Enumerable.Range(0, 100).Select(_ => CandidateToken.Generate()).ToHashSet();

        Assert.Equal(100, tokens.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_token_cannot_be_hashed(string token)
    {
        Assert.Throws<ArgumentException>(() => CandidateToken.Hash(token));
    }

    [Theory]
    [InlineData(CandidateStatus.Invited)]
    [InlineData(CandidateStatus.ContractReady)]
    public void Regenerating_the_link_replaces_the_hash_and_restarts_the_expiry(CandidateStatus status)
    {
        var candidate = InStatus(status);
        var oldHash = candidate.TokenHash;
        var later = Now.AddDays(10);

        var token = candidate.RegenerateToken(later);

        Assert.NotEqual(oldHash, candidate.TokenHash);
        Assert.Equal(CandidateToken.Hash(token), candidate.TokenHash);
        Assert.Equal(later.AddDays(7), candidate.TokenExpiresAt);
        Assert.Equal(status, candidate.Status);
    }

    [Theory]
    [InlineData(CandidateStatus.DetailsSubmitted)]
    [InlineData(CandidateStatus.PendingReview)]
    [InlineData(CandidateStatus.ReadyForActivation)]
    [InlineData(CandidateStatus.Rejected)]
    public void The_link_cannot_be_regenerated_once_the_candidate_can_no_longer_edit(CandidateStatus status)
    {
        var candidate = InStatus(status);
        var hash = candidate.TokenHash;
        var expiry = candidate.TokenExpiresAt;

        Assert.Throws<DomainException>(() => candidate.RegenerateToken(Now.AddDays(1)));

        Assert.Equal(hash, candidate.TokenHash);
        Assert.Equal(expiry, candidate.TokenExpiresAt);
    }
}
