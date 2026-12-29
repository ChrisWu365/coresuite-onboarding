using System.Net;
using CoreSuite.Modules.Identity.Tenants;
using CoreSuite.SharedKernel;
using static CoreSuite.IntegrationTests.DashboardSeed;

namespace CoreSuite.IntegrationTests;

/// <summary>Slice 47: the <c>task</c> filter over HTTP: permissions, unknown values and tenants.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class EmployeeTaskApiTests(ApiFactory factory)
{
    private const string Url = "/api/admin/employees";

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Theory]
    [InlineData("VisaExpired", PermissionKey.SensitiveDataRead)]
    [InlineData("ContractsAwaitingSignature", PermissionKey.ContractsRead)]
    [InlineData("HsOutstanding", PermissionKey.HsRead)]
    [InlineData("VisaExpired", PermissionKey.EmployeesRead)]
    [InlineData("LastDayPassed", PermissionKey.EmployeesRead)]
    [InlineData("VisaExpiresSoon", PermissionKey.SensitiveDataRead)]
    [InlineData("VisaExpiresSoon", PermissionKey.EmployeesRead)]
    [InlineData("RightToWorkMissing", PermissionKey.EmployeesRead)]
    [Trait("AC", "AC-47.10")]
    [Trait("AC", "AC-47.24")]
    [Trait("AC", "AC-56.15")]
    public async Task A_task_without_its_permission_is_403(string task, PermissionKey missing)
    {
        using var admin = await AdminAsync();

        using var response = await admin.GetWithoutAsync($"{Url}?task={task}", missing);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-47.10")]
    public async Task The_last_day_task_and_the_plain_list_need_no_further_permission()
    {
        using var admin = await AdminAsync();
        PermissionKey[] others = [PermissionKey.SensitiveDataRead, PermissionKey.ContractsRead, PermissionKey.HsRead];

        foreach (var url in new[] { Url, $"{Url}?task=LastDayPassed", $"{Url}?task=RightToWorkMissing" })
        {
            using var response = await admin.GetWithoutAsync(url, others);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Theory]
    [InlineData("Nope")]
    [InlineData("1")]
    [Trait("AC", "AC-47.7")]
    public async Task An_unknown_task_is_400(string value)
    {
        using var admin = await AdminAsync();

        using var response = await admin.GetAsync($"{Url}?task={value}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(Url + "?task=HsOutstanding")]
    [InlineData("/api/admin/candidates")]
    [InlineData(DashboardKit.AttentionCountsUrl)]
    [Trait("AC", "AC-47.24")]
    public async Task Without_a_session_the_answer_is_401(string url)
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-47.24")]
    public async Task No_task_returns_another_companys_people()
    {
        using var admin = await AdminAsync();
        var today = EmployeeSiteKit.NzToday();
        var ids = await factory.QueryAsync(async db =>
        {
            var visa = await AddActiveEmployeeAsync(db, "Tenant visa", today.AddDays(-2));
            var soon = await AddActiveEmployeeAsync(db, "Tenant soon", today.AddDays(20));
            var missing = Modules.Hr.Employees.Employee.Import(
                "Tenant missing", $"{Guid.NewGuid():N}@example.com", "Cook",
                new Modules.Hr.Employees.EmployeeProfile(null, null, null, null, null, null, new DateOnly(2024, 1, 1)), today);
            db.Employees.Add(missing);
            var passed = await AddActiveEmployeeAsync(db, "Tenant passed");
            passed.StartOffboarding(today.AddDays(-1), null, today);
            var contract = await AddActiveEmployeeAsync(db, "Tenant contract");
            await AddSentContractAsync(db, contract, DateTimeOffset.UtcNow.AddDays(-1));
            var hs = await AddActiveEmployeeAsync(db, "Tenant hs");
            var document = await AddHsDocumentAsync(db, $"Tenant {Guid.NewGuid():N}");
            await db.SaveChangesAsync();
            AddHsPending(db, hs, document, 1, DateTimeOffset.UtcNow);
            await db.SaveChangesAsync();
            return new Dictionary<string, Guid>
            {
                ["VisaExpired"] = visa.Id,
                ["VisaExpiresSoon"] = soon.Id,
                ["RightToWorkMissing"] = missing.Id,
                ["LastDayPassed"] = passed.Id,
                ["ContractsAwaitingSignature"] = contract.Id,
                ["HsOutstanding"] = hs.Id,
            };
        });
        var tenant = await factory.CreateTenantAsync();
        using var other = await factory.SignInAsync(await factory.CreateMemberAsync(tenant, SystemRole.Owner), tenant);

        foreach (var (task, id) in ids)
        {
            var own = (await admin.AllEmployeesAsync($"?task={task}"));
            Assert.Contains(own, row => row.Id == id);
            Assert.Empty((await other.AllEmployeesAsync($"?task={task}")));
        }
    }
}
