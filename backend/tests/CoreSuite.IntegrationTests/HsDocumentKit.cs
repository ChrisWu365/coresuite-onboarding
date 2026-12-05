using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Features.HsDocuments;
using CoreSuite.Modules.Hr.HsDocuments;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the H&amp;S document tests.</summary>
internal static class HsDocumentKit
{
    public const string Url = "/api/admin/hs-documents";

    public static MultipartFormDataContent Form(
        byte[]? content, string? title = "Fire safety", string? description = null, bool? isMandatory = true,
        string fileName = "fire-safety.pdf", string contentType = "application/pdf")
    {
        var form = new MultipartFormDataContent();
        if (content is not null)
        {
            var file = new ByteArrayContent(content);
            file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            form.Add(file, "file", fileName);
        }

        if (title is not null)
        {
            form.Add(new StringContent(title), "title");
        }

        if (description is not null)
        {
            form.Add(new StringContent(description), "description");
        }

        if (isMandatory is { } mandatory)
        {
            form.Add(new StringContent(mandatory ? "true" : "false"), "isMandatory");
        }

        return form;
    }

    public static async Task<HttpResponseMessage> PostHsAsync(
        HttpClient client, byte[]? content, string? title = "Fire safety", string? description = null, bool? isMandatory = true,
        string fileName = "fire-safety.pdf", string contentType = "application/pdf")
    {
        using var form = Form(content, title, description, isMandatory, fileName, contentType);
        return await client.PostAsync(Url, form);
    }

    public static async Task<HsDocumentResponse> CreateHsOkAsync(HttpClient admin, string title = "Fire safety", byte[]? pdf = null)
    {
        using var response = await PostHsAsync(admin, pdf ?? Pdf(), title);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<HsDocumentResponse>())!;
    }

    public static async Task<HttpResponseMessage> PublishAsync(
        HttpClient client, Guid id, byte[]? content, string fileName = "v.pdf", string contentType = "application/pdf")
    {
        using var form = Form(content, title: null, isMandatory: null, fileName: fileName, contentType: contentType);
        return await client.PostAsync($"{Url}/{id}/versions", form);
    }

    public static async Task<HsDocumentResponse> PublishOkAsync(HttpClient admin, Guid id, byte[]? pdf = null)
    {
        using var response = await PublishAsync(admin, id, pdf ?? Pdf());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<HsDocumentResponse>())!;
    }

    public static Task<HttpResponseMessage> SetActiveAsync(HttpClient client, Guid id, bool isActive) =>
        client.PostAsJsonAsync($"{Url}/{id}/active", new { isActive });

    public static async Task<HsDocumentDetailResponse> GetDetailAsync(HttpClient client, Guid id)
    {
        using var response = await client.GetAsync($"{Url}/{id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<HsDocumentDetailResponse>())!;
    }

    public static Task<HsDocument> HsRowAsync(this ApiFactory factory, Guid id) =>
        factory.QueryAsync(db => db.HsDocuments.AsNoTracking().SingleAsync(row => row.Id == id));

    public static Task<List<HsDocumentVersion>> HsVersionsAsync(this ApiFactory factory, Guid id) =>
        factory.QueryAsync(db => db.HsDocumentVersions.AsNoTracking().Where(row => row.HsDocumentId == id)
            .OrderBy(row => row.Version).ToListAsync());

    public static Task<List<AuditLog>> HsAuditAsync(this ApiFactory factory, Guid id) =>
        factory.QueryAsync(db => db.AuditLogs.AsNoTracking()
            .Where(log => log.EntityType == AuditLog.HsDocumentEntity && log.EntityId == id)
            .OrderBy(log => log.OccurredAt).ThenBy(log => log.Id).ToListAsync());

    public static Task<int> HsDocumentCountAsync(this ApiFactory factory) =>
        factory.QueryAsync(db => db.HsDocuments.CountAsync());
}
