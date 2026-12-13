using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.ContractTemplates;
using static CoreSuite.IntegrationTests.ContractTemplateKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Deactivating and reactivating a template.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class ContractTemplateActiveTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-12.13")]
    public async Task A_deactivated_template_refuses_a_new_version_until_it_is_reactivated()
    {
        using var admin = await AdminAsync();
        var created = await CreateOkAsync(admin);

        using var deactivated = await SetActiveAsync(admin, created.Id, false);
        var refused = await SnapshotAfterAsync(() => PublishAsync(admin, created.Id, Docx("refused")));

        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);
        Assert.False((await deactivated.Content.ReadFromJsonAsync<ContractTemplateResponse>())!.IsActive);
        Assert.Equal(HttpStatusCode.Conflict, refused.Status);
        Assert.Equal(refused.Before, refused.After);
        Assert.Equal(1, (await factory.TemplateRowAsync(created.Id)).CurrentVersion);

        using var reactivated = await SetActiveAsync(admin, created.Id, true);
        Assert.True((await reactivated.Content.ReadFromJsonAsync<ContractTemplateResponse>())!.IsActive);
        Assert.Equal(2, (await PublishOkAsync(admin, created.Id)).LatestVersion);
        Assert.Equal(
            [ContractTemplateAuditActions.Created, ContractTemplateAuditActions.Deactivated, ContractTemplateAuditActions.Reactivated, ContractTemplateAuditActions.VersionPublished],
            (await factory.TemplateAuditAsync(created.Id)).Select(log => log.Action));
    }

    [Fact]
    [Trait("AC", "AC-12.13")]
    public async Task The_refusal_names_the_state_and_keeps_the_existing_versions()
    {
        using var admin = await AdminAsync();
        var created = await CreateOkAsync(admin);
        using var _ = await SetActiveAsync(admin, created.Id, false);

        using var response = await PublishAsync(admin, created.Id, Docx());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("inactive", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Single((await GetDetailAsync(admin, created.Id)).Versions);
    }

    [Fact]
    [Trait("AC", "AC-12.13")]
    public async Task Setting_the_flag_to_its_current_value_changes_nothing_and_writes_no_audit_row()
    {
        using var admin = await AdminAsync();
        var created = await CreateOkAsync(admin);

        using var response = await SetActiveAsync(admin, created.Id, true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(await factory.TemplateAuditAsync(created.Id));
    }

    [Fact]
    [Trait("AC", "AC-12.13")]
    public async Task A_body_without_isActive_is_a_400_and_changes_nothing()
    {
        using var admin = await AdminAsync();
        var created = await CreateOkAsync(admin);

        using var response = await admin.PostAsJsonAsync($"{Url}/{created.Id}/active", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await factory.TemplateRowAsync(created.Id)).IsActive);
    }

    private async Task<(HttpStatusCode Status, (int, int, int, int, string) Before, (int, int, int, int, string) After)> SnapshotAfterAsync(
        Func<Task<HttpResponseMessage>> request)
    {
        var before = await factory.SnapshotAsync();
        using var response = await request();
        return (response.StatusCode, before, await factory.SnapshotAsync());
    }
}
