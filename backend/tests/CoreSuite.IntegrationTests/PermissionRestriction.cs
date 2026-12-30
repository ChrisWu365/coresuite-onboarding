using CoreSuite.Modules.Hr.Features;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Test host only. The system roles cannot express "everything except pay.read", so a request may name permissions to leave out of
/// the caller's role (header <see cref="Header"/>). The filter narrows <see cref="CurrentMember"/> before the action runs, so the
/// handlers see exactly what a custom role would give, and then repeats the middleware's check of the endpoint's own permissions
/// against the narrowed set. Nothing in production code knows about it; without the header it does nothing.
/// </summary>
internal sealed class RestrictedMemberFilter(CurrentMember member) : IAsyncActionFilter
{
    public const string Header = "X-Test-Without-Permissions";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.HttpContext.Request.Headers[Header].ToString() is { Length: > 0 } names)
        {
            var removed = names.Split(',').Select(name => Enum.Parse<PermissionKey>(name)).ToHashSet();
            member.Set(member.Permissions.Where(permission => !removed.Contains(permission)).ToHashSet(), member.SiteLimited);
            if (context.ActionDescriptor.EndpointMetadata.OfType<RequirePermissionAttribute>().Any(attribute => removed.Contains(attribute.Permission)))
            {
                context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
                return;
            }
        }

        await next();
    }
}

internal static class PermissionRestriction
{
    public static IServiceCollection AddRestrictedMemberFilter(this IServiceCollection services) =>
        services.Configure<MvcOptions>(options => options.Filters.Add<RestrictedMemberFilter>());

    /// <summary>One request as an Owner whose role lacks <paramref name="without"/>.</summary>
    public static async Task<HttpResponseMessage> SendWithoutAsync(
        this HttpClient client, HttpMethod method, string url, PermissionKey[] without, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (without.Length > 0)
        {
            request.Headers.TryAddWithoutValidation(RestrictedMemberFilter.Header, string.Join(',', without));
        }

        if (body is not null)
        {
            request.Content = System.Net.Http.Json.JsonContent.Create(body);
        }

        return await client.SendAsync(request);
    }

    public static Task<HttpResponseMessage> GetWithoutAsync(this HttpClient client, string url, params PermissionKey[] without) =>
        client.SendWithoutAsync(HttpMethod.Get, url, without);
}

/// <summary>One combination of the three permissions that guard sensitive details (slice 40).</summary>
internal sealed record Access(string Name, PermissionKey[] Without, WithheldGroup[] Withheld)
{
    private static readonly PermissionKey[] Personal = [PermissionKey.SensitiveDataRead];
    private static readonly PermissionKey[] Health = [PermissionKey.HealthRead];
    private static readonly PermissionKey[] Pay = [PermissionKey.PayRead];

    public static readonly Access Full = new("full", [], []);
    public static readonly Access NoPersonal = new("no-personal", Personal, [WithheldGroup.Personal]);
    public static readonly Access NoHealth = new("no-health", Health, [WithheldGroup.Health]);
    public static readonly Access NoPay = new("no-pay", Pay, [WithheldGroup.Pay]);
    public static readonly Access OnlyPersonal = new("only-personal", [.. Health, .. Pay], [WithheldGroup.Health, WithheldGroup.Pay]);
    public static readonly Access OnlyHealth = new("only-health", [.. Personal, .. Pay], [WithheldGroup.Personal, WithheldGroup.Pay]);
    public static readonly Access OnlyPay = new("only-pay", [.. Personal, .. Health], [WithheldGroup.Personal, WithheldGroup.Health]);
    public static readonly Access Nothing = new("nothing", [.. Personal, .. Health, .. Pay], [WithheldGroup.Personal, WithheldGroup.Health, WithheldGroup.Pay]);

    /// <summary>Each of the three permissions missing alone and held alone, and none of them: the cases AC-31.11 names.</summary>
    public static readonly IReadOnlyList<Access> Restricted = [NoPersonal, NoHealth, NoPay, OnlyPersonal, OnlyHealth, OnlyPay, Nothing];

    /// <summary>xUnit data: the name of every case, full access first.</summary>
    public static IEnumerable<object[]> AllNames => Restricted.Select(access => new object[] { access.Name }).Prepend([Full.Name]);

    /// <summary>xUnit data: the names of the cases that withhold something.</summary>
    public static IEnumerable<object[]> RestrictedNames => Restricted.Select(access => new object[] { access.Name });

    public static Access Named(string name) => name == Full.Name ? Full : Restricted.Single(access => access.Name == name);

    public bool Holds(WithheldGroup group) => !Withheld.Contains(group);
}
