using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.RegularExpressions;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.Modules.Hr.Features.ContractTemplates;
using Microsoft.EntityFrameworkCore;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the contract template tests: Word files built by hand, uploads and what they leave behind.</summary>
internal static partial class ContractTemplateKit
{
    public const string Url = "/api/admin/contract-templates";

    public const string DocxType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private const string W = "xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"";

    /// <summary>A valid template: the three mandatory tags, one of them split over runs the way Word does, plus a marker text.</summary>
    public static byte[] Docx(string marker = "v1", string extraBody = "", string mainType = DocxType + ".main+xml", bool vba = false, string? relationship = null)
    {
        var body = $"<w:p><w:r><w:t xml:space=\"preserve\">{marker} {{{{legal_</w:t></w:r><w:proofErr w:type=\"spellStart\"/><w:r><w:t>full_name}}}}</w:t></w:r></w:p>"
            + "<w:p><w:r><w:t>{{job_role}} at {{ hourly_rate }}</w:t></w:r></w:p>" + extraBody;
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(zip, "[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
                + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>"
                + $"<Override PartName=\"/word/document.xml\" ContentType=\"{mainType}\"/></Types>");
            Add(zip, "_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>");
            Add(zip, "word/document.xml", $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><w:document {W}><w:body>{body}</w:body></w:document>");
            if (relationship is not null)
            {
                Add(zip, "word/_rels/document.xml.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                    + relationship + "</Relationships>");
            }

            if (vba)
            {
                Add(zip, "word/vbaProject.bin", "macros");
            }
        }

        return stream.ToArray();
    }

    /// <summary>A package whose single entry unpacks to far more than the limit but is a few kilobytes on the wire.</summary>
    public static byte[] ZipBomb()
    {
        using var stream = new MemoryStream();
        stream.Write(Docx());
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        using (var entry = zip.CreateEntry("word/media/bomb.bin", CompressionLevel.SmallestSize).Open())
        {
            var block = new byte[1024 * 1024];
            for (var index = 0; index < 52; index++)
            {
                entry.Write(block);
            }
        }

        return stream.ToArray();
    }

    /// <summary>The visible text of the document part of a Word file (tags stripped), to see what a merge produced.</summary>
    public static string TextOf(byte[] docx)
    {
        using var zip = new ZipArchive(new MemoryStream(docx));
        using var reader = new StreamReader(zip.GetEntry("word/document.xml")!.Open());
        return TagRegex().Replace(reader.ReadToEnd(), string.Empty);
    }

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex TagRegex();

    public static MultipartFormDataContent Form(
        byte[]? content, string? title = "Standard agreement", string fileName = "agreement.docx", string contentType = DocxType)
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

        return form;
    }

    public static async Task<HttpResponseMessage> PostTemplateAsync(
        HttpClient client, byte[]? content, string? title = "Standard agreement", string fileName = "agreement.docx", string contentType = DocxType)
    {
        using var form = Form(content, title, fileName, contentType);
        return await client.PostAsync(Url, form);
    }

    public static async Task<ContractTemplateResponse> CreateOkAsync(HttpClient admin, string? title = null, byte[]? docx = null)
    {
        using var response = await PostTemplateAsync(admin, docx ?? Docx(), title ?? $"Agreement {Guid.NewGuid():N}");
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ContractTemplateResponse>())!;
    }

    /// <summary>An invite needs an active template: creates one when the shared database has none.</summary>
    public static async Task EnsureActiveTemplateAsync(HttpClient admin)
    {
        var templates = (await admin.GetFromJsonAsync<List<ContractTemplateResponse>>(Url))!;
        if (!templates.Any(template => template.IsActive))
        {
            await CreateOkAsync(admin);
        }
    }

    public static async Task<HttpResponseMessage> PublishAsync(
        HttpClient client, Guid id, byte[]? content, string fileName = "v.docx", string contentType = DocxType)
    {
        using var form = Form(content, title: null, fileName: fileName, contentType: contentType);
        return await client.PostAsync($"{Url}/{id}/versions", form);
    }

    public static async Task<ContractTemplateResponse> PublishOkAsync(HttpClient admin, Guid id, byte[]? docx = null)
    {
        using var response = await PublishAsync(admin, id, docx ?? Docx("next"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ContractTemplateResponse>())!;
    }

    public static async Task<HttpResponseMessage> PreviewAsync(
        HttpClient client, byte[]? content, string fileName = "preview.docx", string contentType = DocxType)
    {
        using var form = Form(content, title: null, fileName: fileName, contentType: contentType);
        return await client.PostAsync($"{Url}/preview", form);
    }

    public static Task<HttpResponseMessage> SetActiveAsync(HttpClient client, Guid id, bool isActive) =>
        client.PostAsJsonAsync($"{Url}/{id}/active", new { isActive });

    public static async Task<ContractTemplateDetailResponse> GetDetailAsync(HttpClient client, Guid id)
    {
        using var response = await client.GetAsync($"{Url}/{id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ContractTemplateDetailResponse>())!;
    }

    public static Task<ContractTemplate> TemplateRowAsync(this ApiFactory factory, Guid id) =>
        factory.QueryAsync(db => db.ContractTemplates.AsNoTracking().SingleAsync(row => row.Id == id));

    public static Task<List<ContractTemplateVersion>> TemplateVersionsAsync(this ApiFactory factory, Guid id) =>
        factory.QueryAsync(db => db.ContractTemplateVersions.AsNoTracking().Where(row => row.ContractTemplateId == id)
            .OrderBy(row => row.Version).ToListAsync());

    public static Task<List<AuditLog>> TemplateAuditAsync(this ApiFactory factory, Guid id) =>
        factory.QueryAsync(db => db.AuditLogs.AsNoTracking()
            .Where(log => log.EntityType == AuditLog.ContractTemplateEntity && log.EntityId == id)
            .OrderBy(log => log.OccurredAt).ThenBy(log => log.Id).ToListAsync());

    /// <summary>What a request may have changed: templates, versions, documents, audit rows and files in storage.</summary>
    public static async Task<(int Templates, int Versions, int Documents, int Audit, string Files)> SnapshotAsync(this ApiFactory factory)
    {
        var counts = await factory.QueryAsync(async db => (
            await db.ContractTemplates.CountAsync(), await db.ContractTemplateVersions.CountAsync(),
            await db.Documents.CountAsync(), await db.AuditLogs.CountAsync()));
        return (counts.Item1, counts.Item2, counts.Item3, counts.Item4, string.Join('|', factory.StoredFiles()));
    }

    private static void Add(ZipArchive zip, string name, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}
