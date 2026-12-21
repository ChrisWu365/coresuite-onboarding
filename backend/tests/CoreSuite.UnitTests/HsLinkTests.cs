using CoreSuite.Modules.Hr.HsDocuments;
using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

public class HsLinkTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 1, 0, 0, TimeSpan.FromHours(13));

    [Fact]
    [Trait("AC", "AC-05.11")]
    public void Issue_stores_only_the_hash_and_expires_after_the_candidate_link_lifetime()
    {
        var employeeId = Guid.NewGuid();
        var token = LinkToken.Generate();

        var link = HsLink.Issue(employeeId, token, Now);

        Assert.Equal(employeeId, link.EmployeeId);
        Assert.Equal(LinkToken.Hash(token), link.TokenHash);
        Assert.Equal(LinkToken.HashLength, link.TokenHash.Length);
        Assert.NotEqual(token, link.TokenHash);
        Assert.Equal(Now.ToUniversalTime() + TimeSpan.FromDays(7), link.ExpiresAt);
        Assert.Equal(TimeSpan.Zero, link.ExpiresAt.Offset);
    }
}
