using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

public class CurrentUserExtensionsTests
{
    [Fact]
    public void RequireUserId_returns_the_subject_of_a_signed_in_user()
    {
        var subject = Guid.NewGuid().ToString();

        Assert.Equal(subject, new StubCurrentUser(subject).RequireUserId());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RequireUserId_throws_when_the_request_has_no_subject(string? userId)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => new StubCurrentUser(userId).RequireUserId());

        Assert.Contains("subject", exception.Message, StringComparison.Ordinal);
    }

    private sealed class StubCurrentUser(string? userId) : ICurrentUser
    {
        public string? UserId { get; } = userId;
    }
}
