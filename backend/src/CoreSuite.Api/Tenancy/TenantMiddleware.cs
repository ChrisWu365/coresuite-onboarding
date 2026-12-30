using CoreSuite.Modules.Hr.Features.DataExport;
using CoreSuite.Modules.Hr.Tenancy;
using CoreSuite.Modules.Identity.Platform;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Finbuckle.MultiTenant.Abstractions;
using Finbuckle.MultiTenant.AspNetCore.Extensions;
using Microsoft.Extensions.Primitives;

namespace CoreSuite.Api.Tenancy;

/// <summary>
/// Gives a <see cref="TenantAccessMode.Member"/> endpoint its tenant: reads <c>X-Tenant-Id</c>, asks the
/// <see cref="TenantAccessGuard"/> (membership and role are read from the database on every request) and sets the tenant
/// for the rest of the request. Then it checks the permissions the endpoint names (<see cref="RequirePermissionAttribute"/> or
/// <see cref="AnyMemberAttribute"/>) against the member's role, or answers 403. Runs after authorization, so 401 comes first;
/// the permission's 403 comes before model binding, validation and any lookup (AC-31.8). Every member answer past the access
/// check, a refusal included, carries <c>X-Access-Version</c> (slice 55).
/// A <see cref="TenantAccessMode.PortalLink"/> endpoint gets the tenant of its link and ignores the header; when that tenant has
/// no access (the guard decides) it answers 403 <c>unavailable</c>, and an unknown link goes on to its 404. Every other
/// endpoint (<c>me</c>, health, sign-in) ignores the header and has no tenant.
/// </summary>
public sealed class TenantMiddleware(RequestDelegate next)
{
    private const string AccessVersionHeader = "X-Access-Version";

    public async Task InvokeAsync(HttpContext context, TenantAccessGuard guard, ICurrentUser currentUser, CurrentMember currentMember, PortalLinkTenants portalLinks)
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

            // No member is behind a link, so it is not limited to sites: the link itself names the one person.
            context.SetTenantInfo<TenantInfo>(HrTenant.Of(tenantId, SiteScope.Everyone), resetServiceProviderScope: false);
            await next(context);
            return;
        }

        if (mode == TenantAccessMode.Platform)
        {
            // The platform right is read from the database on every request, so taking it away applies at once (AC-34.4).
            if (!await context.RequestServices.GetRequiredService<PlatformAccess>().IsAdminAsync(currentUser.UserId, context.RequestAborted))
            {
                await WriteForbiddenAsync(context, PlatformErrors.Forbidden);
                return;
            }

            await next(context);
            return;
        }

        if (mode is not (TenantAccessMode.Member or TenantAccessMode.ExportTicket))
        {
            await next(context);
            return;
        }

        var result = mode == TenantAccessMode.ExportTicket ? await ResolveTicketAsync(context, guard) : await Resolve(context, guard, currentUser);
        if (result.IsFailure)
        {
            await WriteForbiddenAsync(context, result.Error);
            return;
        }

        var member = result.Value;
        // Set when the answer starts, so it survives an exception handler that clears the headers, and precedes a streamed body.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[AccessVersionHeader] = member.AccessVersion;
            return Task.CompletedTask;
        });
        // A limited member reaches only what was opened to them (slice 55): closed by default, the same answer for every id.
        var closedToLimited = member.SiteLimited && context.GetEndpoint()?.Metadata.GetMetadata<OpenToSiteLimitedAttribute>() is null;
        if (closedToLimited || !Permitted(context.GetEndpoint(), member.Permissions))
        {
            await WriteForbiddenAsync(context, PermissionErrors.PermissionDenied);
            return;
        }

        currentMember.Set(member.Permissions, member.SiteLimited);
        currentMember.SetTenant(member.Tenant.Id);
        var scope = member.SiteLimited ? SiteScope.Only(member.SiteIds) : SiteScope.Everyone;
        context.SetTenantInfo<TenantInfo>(HrTenant.Of(member.Tenant.Id, scope, member.Tenant.Name), resetServiceProviderScope: false);
        await next(context);
    }

    // A browser download has no bearer token: the cookie names the member and the company, and the same guard decides. The
    // header and any session are ignored. The services are resolved here, before the tenant is set, like the guard.
    private static async Task<Result<MemberAccess>> ResolveTicketAsync(HttpContext context, TenantAccessGuard guard)
    {
        var tickets = context.RequestServices.GetRequiredService<ExportTickets>();
        var ticket = Guid.TryParse(context.Request.RouteValues["id"] as string, out var exportId) ? tickets.Read(context.Request, exportId) : null;
        if (ticket is null)
        {
            return Result.Failure<MemberAccess>(DataExportErrors.TicketInvalid);
        }

        var members = context.RequestServices.GetRequiredService<IDataExportMembers>();
        return await members.SecurityStampAsync(ticket.UserId, context.RequestAborted) == ticket.SecurityStamp
            ? await guard.CheckAsync(ticket.UserId.ToString(), ticket.TenantId, context.RequestAborted, forExport: true)
            : Result.Failure<MemberAccess>(DataExportErrors.TicketInvalid);
    }

    // Every permission an endpoint names is needed (all of them). An endpoint that names none and is not [AnyMember] is refused:
    // a forgotten attribute closes the endpoint instead of opening it (a test also fails for it, AC-31.5).
    private static bool Permitted(Endpoint? endpoint, IReadOnlySet<PermissionKey> held)
    {
        // A named permission wins over [AnyMember]: an endpoint that carries both fails closed (a test also fails for it).
        var needed = endpoint?.Metadata.GetOrderedMetadata<RequirePermissionAttribute>() ?? [];
        if (needed.Count > 0)
        {
            return needed.All(attribute => held.Contains(attribute.Permission));
        }

        return endpoint?.Metadata.GetMetadata<AnyMemberAttribute>() is not null;
    }

    private static async Task<Result<MemberAccess>> Resolve(HttpContext context, TenantAccessGuard guard, ICurrentUser currentUser)
    {
        StringValues values = context.Request.Headers[TenantAccessAttribute.HeaderName];
        // Two header lines are ambiguous: refuse rather than pick one. A single line holding a list is no tenant id either.
        return values.Count > 1
            ? Result.Failure<MemberAccess>(TenantAccessErrors.NotAllowed)
            : await guard.CheckAsync(
                currentUser.UserId, values.Count == 1 ? values[0] : null, context.RequestAborted,
                forExport: context.GetEndpoint()?.Metadata.GetMetadata<OpenWhileLeavingAttribute>() is not null);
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
