namespace CoreSuite.SharedKernel;

/// <summary>
/// Names a permission an admin endpoint needs; repeat it when the endpoint needs several (all are required). The check runs in
/// the tenant middleware, after the tenant check and before model binding, so a member without the permission gets
/// 403 <c>permission_denied</c> before any validation or lookup. An admin endpoint carries this or <see cref="AnyMemberAttribute"/>;
/// a test fails for one that has neither.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class RequirePermissionAttribute(PermissionKey permission) : Attribute
{
    public PermissionKey Permission { get; } = permission;
}

/// <summary>
/// An admin endpoint any member of the tenant may call, whatever the role: the middleware checks nothing and the handler decides by
/// <see cref="ICurrentMember"/> (the dashboard trims its answer to the permissions; a file download needs the permission of its kind of
/// file). A handler that refuses returns <see cref="PermissionErrors.PermissionDenied"/>, the same 403 the middleware writes.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = true)]
public sealed class AnyMemberAttribute : Attribute;
