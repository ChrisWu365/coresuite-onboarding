using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Identity.Tenants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.DataExportKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Who may start a download: the code, then the one-time ticket in the cookie.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DataExportAccessTests(ApiFactory factory)
{
    [Fact]
    [Trait("AC", "AC-51.2")]
    public async Task A_code_works_once_a_wrong_one_counts_and_the_locked_account_is_refused()
    {
        var company = await factory.NewExportCompanyAsync();
        var code = await TwoFactorKit.NextCodeAsync(factory, company.Owner.Email);
        using (var first = await factory.PrepareAsync(company, code))
        {
            Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        }

        using (var used = await factory.PrepareAsync(company, code))
        {
            Assert.Equal(HttpStatusCode.BadRequest, used.StatusCode);
            Assert.Contains("\"code\"", await used.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        for (var i = 0; i < 4; i++)
        {
            var wrong = TwoFactorKit.WrongCode(await TwoFactorKit.NextCodeAsync(factory, company.Owner.Email));
            using var refused = await factory.PrepareAsync(company, wrong);
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        }

        using var locked = await factory.PrepareAsync(company);
        Assert.Equal(HttpStatusCode.Conflict, locked.StatusCode);
        Assert.Contains("locked", await locked.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(["AccountLocked"], await factory.OwnerStringsAsync($"SELECT action FROM identity.audit_logs WHERE user_id = '{company.Owner.Id}' AND action = 'AccountLocked'"));
    }

    [Fact]
    [Trait("AC", "AC-51.3")]
    public async Task The_cookie_downloads_its_export_once_and_nothing_else()
    {
        var company = await factory.NewExportCompanyAsync();
        var replaced = await factory.PrepareOkAsync(company);
        var prepared = await factory.PrepareOkAsync(company);
        Assert.Contains("coresuite-export=", prepared.Cookie, StringComparison.Ordinal);

        await RefusedAsync(prepared.Id, null, HttpStatusCode.Forbidden);
        await RefusedAsync(prepared.Id, prepared.Cookie[..^4] + "AAAA", HttpStatusCode.Forbidden);
        await RefusedAsync(prepared.Id, replaced.Cookie, HttpStatusCode.Forbidden);
        await RefusedAsync(replaced.Id, replaced.Cookie, HttpStatusCode.Conflict);
        using (var ok = await DownloadAsync(factory, prepared.Id, prepared.Cookie))
        {
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
            Assert.Matches("^coresuite-export-\\d{4}-\\d{2}-\\d{2}\\.zip$", ok.Content.Headers.ContentDisposition!.FileName!);
            Assert.Equal("application/zip", ok.Content.Headers.ContentType!.MediaType);
            Assert.True(ok.Headers.CacheControl!.NoStore);
            Assert.NotEmpty(Unzip(await ok.Content.ReadAsByteArrayAsync()));
        }

        await RefusedAsync(prepared.Id, prepared.Cookie, HttpStatusCode.Conflict);
        Assert.Equal(
            ["Completed", "NotStarted"],
            await factory.OwnerStringsAsync($"SELECT status FROM hr.data_exports WHERE tenant_id = '{company.TenantId}' ORDER BY status"));
    }

    [Fact]
    [Trait("AC", "AC-51.3")]
    public async Task Two_downloads_at_the_same_moment_give_one_file()
    {
        var company = await factory.NewExportCompanyAsync();
        var prepared = await factory.PrepareOkAsync(company);

        var both = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => DownloadAsync(factory, prepared.Id, prepared.Cookie)));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], both.Select(response => response.StatusCode).Order());
    }

    [Fact]
    [Trait("AC", "AC-51.3")]
    [Trait("AC", "AC-51.18")]
    public async Task A_late_download_is_refused_and_the_entry_reads_not_started()
    {
        var company = await factory.NewExportCompanyAsync();
        var prepared = await factory.PrepareOkAsync(company);
        await factory.OwnerExecuteAsync($"UPDATE hr.data_exports SET requested_at = now() - interval '6 minutes' WHERE id = '{prepared.Id}'");

        await RefusedAsync(prepared.Id, prepared.Cookie, HttpStatusCode.Conflict);

        Assert.Contains("\"status\":\"NotStarted\"", await company.Client.GetStringAsync(Url), StringComparison.Ordinal);
    }

    [Theory]
    [Trait("AC", "AC-51.3")]
    [Trait("AC", "AC-51.4")]
    [InlineData("removed")]
    [InlineData("suspended")]
    [InlineData("demoted")]
    [InlineData("stamp")]
    public async Task The_ticket_ends_with_the_access_or_the_sign_in_it_was_made_with(string change)
    {
        var company = await factory.NewExportCompanyAsync();
        var prepared = await factory.PrepareOkAsync(company);
        await (change switch
        {
            "removed" => factory.RemoveMemberAsync(company.TenantId, company.Owner.Id),
            "demoted" => factory.ChangeRoleAsync(company.TenantId, company.Owner.Id, SystemRole.Admin),
            "suspended" => factory.OwnerExecuteAsync($"UPDATE identity.tenants SET status = 'Suspended' WHERE id = '{company.TenantId}'"),
            _ => factory.OwnerExecuteAsync($"UPDATE identity.\"AspNetUsers\" SET \"SecurityStamp\" = 'other' WHERE \"Id\" = '{company.Owner.Id}'"),
        });

        await RefusedAsync(prepared.Id, prepared.Cookie, HttpStatusCode.Forbidden);

        Assert.Equal(["Prepared"], await factory.OwnerStringsAsync($"SELECT status FROM hr.data_exports WHERE id = '{prepared.Id}'"));
    }

    [Fact]
    [Trait("AC", "AC-51.1")]
    [Trait("AC", "AC-51.13")]
    public async Task Only_an_owner_sees_the_list_newest_first_and_it_stays_in_its_company()
    {
        var company = await factory.NewExportCompanyAsync();
        using var admin = await factory.SignInAsync(await factory.CreateMemberAsync(company.TenantId, SystemRole.Admin), company.TenantId);
        using (var denied = await admin.GetAsync(Url))
        {
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        }

        var first = await factory.PrepareOkAsync(company);
        var second = await factory.PrepareOkAsync(company);
        var other = await factory.NewExportCompanyAsync();

        var list = await company.Client.GetFromJsonAsync<System.Text.Json.JsonElement>(Url);

        var entries = list.GetProperty("exports").EnumerateArray().ToList();
        Assert.Equal([second.Id, first.Id], entries.Select(entry => entry.GetProperty("id").GetGuid()));
        Assert.Equal(company.Owner.Email, entries[0].GetProperty("requestedByEmail").GetString());
        Assert.Equal("Prepared", entries[0].GetProperty("status").GetString());
        Assert.Equal("{\"exports\":[]}", await other.Client.GetStringAsync(Url));
    }

    [Fact]
    [Trait("AC", "AC-51.3")]
    public void The_api_routes_without_a_bearer_token_are_these()
    {
        var open = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.StartsWith("api/", StringComparison.OrdinalIgnoreCase))
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null || endpoint.Metadata.GetMetadata<IAuthorizeData>() is null)
            .Select(endpoint => endpoint.RoutePattern.RawText!)
            .Where(pattern => !pattern.StartsWith("api/public/", StringComparison.OrdinalIgnoreCase));

        Assert.Equal(["api/data-exports/{id:guid}/file"], open.Distinct());
    }

    private async Task RefusedAsync(Guid id, string? cookie, HttpStatusCode status)
    {
        using var response = await DownloadAsync(factory, id, cookie);
        Assert.Equal(status, response.StatusCode);
    }
}
