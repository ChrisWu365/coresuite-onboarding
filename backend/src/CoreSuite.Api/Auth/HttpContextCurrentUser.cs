using CoreSuite.SharedKernel;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace CoreSuite.Api.Auth;

public sealed class HttpContextCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public string? UserId => accessor.HttpContext?.User.FindFirst(Claims.Subject)?.Value;
}
