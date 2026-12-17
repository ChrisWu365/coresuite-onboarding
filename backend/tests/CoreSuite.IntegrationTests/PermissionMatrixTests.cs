using System.Net;
using System.Text.RegularExpressions;
using CoreSuite.Modules.Identity.Tenants;

namespace CoreSuite.IntegrationTests;

/// <summary>
/// Slice 31, AC-31.4 and AC-31.6: every admin route called as <c>Member</c>, <c>Admin</c> and <c>Owner</c>, compared with the
/// table in the slice doc (<see cref="PermissionExpectations"/>). A route a role may call must get past the permission check
/// (whatever it answers then: the ids and bodies here are made up, so it is 400, 404 or 415, never <c>permission_denied</c>);
/// a route it may not call answers 403 <c>permission_denied</c>.
/// </summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public partial class PermissionMatrixTests(ApiFactory factory)
{
    [GeneratedRegex(@"\{[^}:]*:guid\}")]
    private static partial Regex GuidParameter();

    [GeneratedRegex(@"\{key\}")]
    private static partial Regex KeyParameter();

    private static string UrlOf(string pattern) =>
        "/" + KeyParameter().Replace(GuidParameter().Replace(pattern, _ => Guid.NewGuid().ToString()), "AgreementReady");

    // An upload route accepts multipart only: routing answers 415 before any middleware runs for a JSON body, so it is asked again as a form.
    private static async Task<HttpResponseMessage> CallAsync(HttpClient client, string route, string tenant)
    {
        var space = route.IndexOf(' ', StringComparison.Ordinal);
        var (method, url) = (new HttpMethod(route[..space]), UrlOf(route[(space + 1)..]));
        var response = await TenantKit.SendAsync(client, method, url, tenant, new { });
        if (response.StatusCode != HttpStatusCode.UnsupportedMediaType)
        {
            return response;
        }

        response.Dispose();
        using var request = new HttpRequestMessage(method, url) { Content = new MultipartFormDataContent() };
        request.Headers.TryAddWithoutValidation(CoreSuite.SharedKernel.TenantAccessAttribute.HeaderName, tenant);
        return await client.SendAsync(request);
    }

    [Theory]
    [InlineData(SystemRole.Member)]
    [InlineData(SystemRole.Admin)]
    [InlineData(SystemRole.Owner)]
    [Trait("AC", "AC-31.4")]
    [Trait("AC", "AC-31.6")]
    public async Task Every_admin_route_answers_as_the_permission_table_says(SystemRole role)
    {
        // A tenant of its own: the Owner and Admin calls below include real list-wide actions (retry all failed emails).
        var tenant = await factory.CreateTenantAsync();
        var user = await factory.CreateMemberAsync(tenant, role);
        using var client = await factory.SignInAsync(user, tenant);
        var held = PermissionExpectations.Of(role.ToString());

        var wrong = new List<string>();
        foreach (var (route, needed) in PermissionExpectations.Routes)
        {
            using var response = await CallAsync(client, route, tenant);
            var denied = response.StatusCode == HttpStatusCode.Forbidden && await ProblemTestKit.ReasonOrNullAsync(response) == "permission_denied";
            var shouldBeDenied = !(PermissionExpectations.HandlerChecks.TryGetValue(route, out var byHandler) ? byHandler : needed).All(held.Contains);
            if (denied != shouldBeDenied)
            {
                wrong.Add($"{role} {route}: expected {(shouldBeDenied ? "permission_denied" : "past the check")}, got {(int)response.StatusCode}");
            }
        }

        Assert.Empty(wrong);
    }
}
