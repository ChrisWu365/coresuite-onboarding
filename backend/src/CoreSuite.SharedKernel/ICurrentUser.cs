namespace CoreSuite.SharedKernel;

/// <summary>The caller of the current request, as identified by the access token.</summary>
public interface ICurrentUser
{
    /// <summary>The token's <c>sub</c> claim, or <c>null</c> when the request is anonymous.</summary>
    string? UserId { get; }
}
