namespace CoreSuite.SharedKernel;

/// <summary>
/// Opens an admin endpoint to a member who is limited to some sites (slice 55). Without it such a member gets 403
/// <c>permission_denied</c> from the tenant middleware, so a new endpoint is closed until somebody decides otherwise. It grants
/// nothing by itself: the endpoint's permissions still apply.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = true)]
public sealed class OpenToSiteLimitedAttribute : Attribute;
