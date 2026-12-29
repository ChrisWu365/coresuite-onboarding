using System.Net;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.EmployeeImportKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Who may use the import (AC-54.1): all four permissions, checked before the file is read.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce), Trait("AC", "AC-54.1")]
public class EmployeeImportAuthorizationTests(ApiFactory factory)
{
    private static readonly (HttpMethod Method, string Url)[] Routes =
        [(HttpMethod.Get, Url + "/template"), (HttpMethod.Post, PreviewUrl), (HttpMethod.Post, Url)];

    [Fact]
    public async Task Signed_out_is_401_and_a_member_role_is_403_permission_denied_without_any_file()
    {
        var tenant = await factory.CreateTenantAsync(Unique("Rights"));
        using var member = await factory.SignInAsync(await factory.CreateMemberAsync(tenant, SystemRole.Member), tenant);
        using var anonymous = factory.CreateClient();

        foreach (var (method, url) in Routes)
        {
            using var signedOut = await anonymous.SendAsync(new HttpRequestMessage(method, url));
            using var refused = await member.SendAsync(new HttpRequestMessage(method, url));

            Assert.Equal(HttpStatusCode.Unauthorized, signedOut.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
            Assert.Equal("permission_denied", await ProblemTestKit.ReasonOrNullAsync(refused));
        }
    }

    public static TheoryData<PermissionKey> Needed => new(
        PermissionKey.EmployeesManage, PermissionKey.SitesManage, PermissionKey.SensitiveDataRead, PermissionKey.PayRead);

    [Theory]
    [MemberData(nameof(Needed))]
    public async Task A_member_lacking_one_of_the_four_permissions_is_403_on_every_route(PermissionKey missing)
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

        foreach (var (method, url) in Routes)
        {
            using var refused = await admin.SendWithoutAsync(method, url, [missing]);

            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        }
    }

    [Fact]
    public async Task A_custom_role_with_exactly_the_four_permissions_imports_people()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        using var client = await WithRoleAsync(admin, "employees.manage", "sites.manage", "sensitive_data.read", "pay.read");
        var person = new ImportPerson { Site = Unique("Depot") };

        using var template = await client.GetAsync(Url + "/template");
        var result = await ImportOkAsync(client, Book(person));

        Assert.Equal(HttpStatusCode.OK, template.StatusCode);
        Assert.Equal(1, result.Imported);
        Assert.Equal([person.Site], result.SitesCreated);
    }

    [Theory]
    [InlineData("pay.read")]
    [InlineData("sensitive_data.read")]
    [InlineData("sites.manage")]
    [InlineData("employees.manage")]
    public async Task A_custom_role_without_one_of_them_is_403_permission_denied_on_every_route(string missing)
    {
        string[] needed = ["employees.manage", "sites.manage", "sensitive_data.read", "pay.read"];
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        using var client = await WithRoleAsync(admin, [.. needed.Where(permission => permission != missing)]);

        foreach (var (method, url) in Routes)
        {
            using var refused = await client.SendAsync(new HttpRequestMessage(method, url));

            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
            Assert.Equal("permission_denied", await ProblemTestKit.ReasonOrNullAsync(refused));
        }
    }

    private async Task<HttpClient> WithRoleAsync(HttpClient admin, params string[] permissions)
    {
        var role = await RolesKit.CreateRoleOkAsync(admin, permissions);
        return (await factory.MemberWithAsync(DefaultTenant.Id, role.Id)).Client;
    }
}
