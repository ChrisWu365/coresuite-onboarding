using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Finbuckle.MultiTenant.Abstractions;
using Finbuckle.MultiTenant.AspNetCore.Extensions;
using Microsoft.Extensions.Primitives;

namespace CoreSuite.Api.Tenancy;

/// <summary>
/// Gives a <see cref="TenantAccessMode.Member"/> endpoint its tenant: reads <c>X-Tenant-Id</c>, asks the
/// <see cref="TenantAccessGuard"/> (membership is read from the database on every request) and sets the tenant
/// for the rest of the request, or answers 403. Runs after authorization, so 401 and the role's 403 come first.
/// A <see cref="TenantAccessMode.PortalLink"/> endpoint gets the tenant of its link and ignores the header; when that tenant has
/// no access (the guard decides) it answers 403 <c>unavailable</c>, and an unknown link goes on to its 404. Every other
/// endpoint (<c>me</c>, health, sign-in) ignores the header and has no tenant.
/// </summary>
public sealed class TenantMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, TenantAccessGuard guard, ICurrentUser currentUser, PortalLinkTenants portalLinks)
    {
        var mode = context.GetEndpoint()?.Metadata.GetMetadata<TenantAccessAttribute>()?.Mode;
        if (mode == TenantAccessMode.PortalLink)
        {
            // The header is ignored: the link decides. An unknown token gets a tenant that owns nothing, so the handler answers 404.
            var tenantId = await portalLinks.FindAsync(context.Request.RouteValues["token"] as string, context.RequestAborted);
            var access = await guard.CheckPortalLinkAsync(tenantId, context.RequestAborted);
            if (access.IsFailure)
            {
                await WriteForbiddenAsync(context, access.Error);
                return;
            }

            context.SetTenantInfo(new TenantInfo { Id = tenantId, Identifier = tenantId }, resetServiceProviderScope: false);
            await next(context);
            return;
        }

        if (mode != TenantAccessMode.Member)
        {
            await next(context);
            return;
        }

        var result = await Resolve(context, guard, currentUser);
        if (result.IsFailure)
        {
            await WriteForbiddenAsync(context, result.Error);
            return;
        }

        context.SetTenantInfo(new TenantInfo { Id = result.Value.Id, Identifier = result.Value.Id, Name = result.Value.Name }, resetServiceProviderScope: false);
        await next(context);
    }

    private static async Task<Result<TenantSummary>> Resolve(HttpContext context, TenantAccessGuard guard, ICurrentUser currentUser)
    {
        StringValues values = context.Request.Headers[TenantAccessAttribute.HeaderName];
        // Two header lines are ambiguous: refuse rather than pick one. A single line holding a list is no tenant id either.
        return values.Count > 1
            ? Result.Failure<TenantSummary>(TenantAccessErrors.NotAllowed)
            : await guard.CheckAsync(currentUser.UserId, values.Count == 1 ? values[0] : null, context.RequestAborted);
    }

    // Same body and headers as ResultControllerBase answers an ErrorKind.Forbidden on an admin controller (ProblemDetails with reason).
    private static async Task WriteForbiddenAsync(HttpContext context, Error error)
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        await Results.Problem(
            detail: error.Message,
            statusCode: StatusCodes.Status403Forbidden,
            extensions: new Dictionary<string, object?> { [ResultControllerBase.ReasonExtension] = error.Code })
            .ExecuteAsync(context);
    }
}
