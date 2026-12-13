using System.Net;
using System.Net.Http.Json;
using System.Text;
using CoreSuite.Modules.Hr.Features.HsDocuments;
using CoreSuite.Modules.Hr.HsDocuments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.HsDocumentKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>A Word upload becomes the PDF that is stored (AC-15.1 to AC-15.4); a converter failure changes nothing.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class HsWordUploadTests(ApiFactory factory)
{
    private static readonly byte[] ConvertedPdf = Encoding.ASCII.GetBytes(FakePdfConverter.Output);

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static Task<HttpResponseMessage> PostWordAsync(HttpClient client, byte[]? docx, string title = "Word policy", string fileName = "Fire Safety.docx", bool mandatory = true, string? quiz = DefaultQuiz) =>
        PostHsAsync(client, docx, title, null, mandatory, fileName, ContractTemplateKit.DocxType, quiz);

    private static Task<HttpResponseMessage> PublishWordAsync(HttpClient client, Guid id, byte[]? docx, string fileName = "Version two.docx", string? quiz = DefaultQuiz) =>
        PublishAsync(client, id, docx, fileName, ContractTemplateKit.DocxType, quiz);

    /// <summary>Everything a refused upload must leave untouched.</summary>
    private async Task<(int Documents, int Rows, int Versions, int Audit, string Files)> SnapshotAsync()
    {
        var counts = await factory.QueryAsync(async db => (
            await db.Documents.CountAsync(), await db.HsDocuments.CountAsync(), await db.HsDocumentVersions.CountAsync(), await db.AuditLogs.CountAsync()));
        return (counts.Item1, counts.Item2, counts.Item3, counts.Item4, string.Join('|', factory.StoredFiles()));
    }

    [Fact]
    [Trait("AC", "AC-15.1")]
    [Trait("AC", "AC-15.5")]
    public async Task A_docx_is_converted_before_storing_and_only_the_pdf_named_after_it_is_kept_on_create()
    {
        using var admin = await AdminAsync();
        var docx = ContractTemplateKit.Docx("create");
        var filesBefore = factory.StoredFiles().Count;

        using var response = await PostWordAsync(admin, docx, fileName: @"C:\hs\Fire Safety.DOCX");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<HsDocumentResponse>())!;
        Assert.Equal("Fire Safety.pdf", body.CurrentDocument.OriginalFileName);
        Assert.Equal(ConvertedPdf.Length, body.CurrentDocument.SizeBytes);
        Assert.Equal(docx, factory.PdfConverter.Received.Last());
        Assert.Equal(filesBefore + 1, factory.StoredFiles().Count);
        Assert.Equal(ConvertedPdf, await admin.GetByteArrayAsync($"/api/admin/documents/{body.CurrentDocument.Id}/content"));
        var version = Assert.Single((await HsDocumentKit.GetDetailAsync(admin, body.Id)).Versions);
        Assert.Equal(HsSourceFormat.Word, version.SourceFormat);
        Assert.Equal(3, version.Quiz!.Count);
        Assert.Equal(HsSourceFormat.Word, Assert.Single(await factory.HsVersionsAsync(body.Id)).SourceFormat);
    }

    [Fact]
    [Trait("AC", "AC-15.1")]
    public async Task A_docx_published_as_a_new_version_becomes_the_current_pdf_and_the_old_version_stays_a_pdf()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);

        using var response = await PublishWordAsync(admin, created.Id, ContractTemplateKit.Docx("v2"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<HsDocumentResponse>())!;
        Assert.Equal((2, "Version two.pdf"), (body.CurrentVersion, body.CurrentDocument.OriginalFileName));
        Assert.Equal(ConvertedPdf, await admin.GetByteArrayAsync($"/api/admin/documents/{body.CurrentDocument.Id}/content"));
        var versions = (await HsDocumentKit.GetDetailAsync(admin, created.Id)).Versions;
        Assert.Equal([HsSourceFormat.Word, HsSourceFormat.Pdf], versions.Select(version => version.SourceFormat));
        Assert.Equal(created.CurrentDocument.Id, versions[1].Document.Id);
    }

    [Fact]
    [Trait("AC", "AC-15.2")]
    public async Task A_pdf_upload_is_stored_as_it_is_without_the_converter_and_marked_pdf()
    {
        using var admin = await AdminAsync();
        var received = factory.PdfConverter.Received.Count;
        var pdf = Pdf();

        var created = await CreateHsOkAsync(admin, pdf: pdf);

        Assert.Equal(received, factory.PdfConverter.Received.Count);
        Assert.Equal(pdf, await admin.GetByteArrayAsync($"/api/admin/documents/{created.CurrentDocument.Id}/content"));
        Assert.Equal(HsSourceFormat.Pdf, (await HsDocumentKit.GetDetailAsync(admin, created.Id)).Versions[0].SourceFormat);
    }

    [Fact]
    [Trait("AC", "AC-15.3")]
    public async Task A_file_that_is_neither_a_valid_pdf_nor_a_valid_docx_is_400_on_file_and_nothing_is_converted_or_stored()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);
        var before = await SnapshotAsync();
        var received = factory.PdfConverter.Received.Count;
        const string message = "File must be a PDF or a Word document (.docx).";

        using var text = await PostWordAsync(admin, "plain text"u8.ToArray(), fileName: "notes.docx");
        using var pdfNamedDocx = await PostWordAsync(admin, Pdf(), fileName: "fake.docx");
        using var docxNamedPdf = await PostHsAsync(admin, ContractTemplateKit.Docx(), fileName: "fake.pdf");
        using var oldWord = await PostWordAsync(admin, ContractTemplateKit.Docx(), fileName: "old.doc");
        using var macros = await PostWordAsync(admin, ContractTemplateKit.Docx(vba: true));
        using var linked = await PostWordAsync(admin, ContractTemplateKit.Docx(relationship: "<Relationship Id=\"rId9\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/image\" Target=\"http://evil.example/x.png\" TargetMode=\"External\"/>"));
        using var bomb = await PostWordAsync(admin, ContractTemplateKit.ZipBomb());
        using var publish = await PublishWordAsync(admin, created.Id, "plain text"u8.ToArray(), "notes.docx");

        await AssertFieldErrorAsync(text, HttpStatusCode.BadRequest, "file", message);
        await AssertFieldErrorAsync(pdfNamedDocx, HttpStatusCode.BadRequest, "file", message);
        await AssertFieldErrorAsync(docxNamedPdf, HttpStatusCode.BadRequest, "file", message);
        await AssertFieldErrorAsync(oldWord, HttpStatusCode.BadRequest, "file", message);
        await AssertFieldErrorAsync(macros, HttpStatusCode.BadRequest, "file", "Macro-enabled Word files are not accepted; save the template as a plain .docx.");
        await AssertFieldErrorAsync(linked, HttpStatusCode.BadRequest, "file", "Word document must not link to external content.");
        await AssertFieldErrorAsync(bomb, HttpStatusCode.BadRequest, "file", "The file is too large when unpacked.");
        await AssertFieldErrorAsync(publish, HttpStatusCode.BadRequest, "file", message);
        Assert.Equal(before, await SnapshotAsync());
        Assert.Equal(received, factory.PdfConverter.Received.Count);
    }

    [Fact]
    [Trait("AC", "AC-15.4")]
    public async Task A_converter_that_is_down_is_502_and_a_create_stores_nothing()
    {
        using var admin = await AdminAsync();
        var before = await SnapshotAsync();

        using var response = await factory.WithFailingConverterAsync(() => PostWordAsync(admin, ContractTemplateKit.Docx()));

        await AssertBadGatewayAsync(response);
        Assert.Equal(before, await SnapshotAsync());
    }

    [Fact]
    [Trait("AC", "AC-15.4")]
    public async Task A_converter_that_is_down_is_502_and_a_publish_leaves_the_current_version_unchanged()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);
        var before = await SnapshotAsync();

        using var response = await factory.WithFailingConverterAsync(() => PublishWordAsync(admin, created.Id, ContractTemplateKit.Docx()));

        await AssertBadGatewayAsync(response);
        Assert.Equal(before, await SnapshotAsync());
        Assert.Equal(1, (await factory.HsRowAsync(created.Id)).CurrentVersion);
        Assert.Single(await factory.HsAuditAsync(created.Id));
    }

    [Theory]
    [InlineData("not a pdf")]
    [InlineData("")]
    [Trait("AC", "AC-15.4")]
    public async Task A_converter_answer_that_is_not_a_pdf_is_502_and_nothing_is_stored(string answer)
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);
        var before = await SnapshotAsync();
        factory.PdfConverter.OutputOverride = Encoding.ASCII.GetBytes(answer);
        try
        {
            using var create = await PostWordAsync(admin, ContractTemplateKit.Docx());
            using var publish = await PublishWordAsync(admin, created.Id, ContractTemplateKit.Docx());

            await AssertBadGatewayAsync(create);
            await AssertBadGatewayAsync(publish);
        }
        finally
        {
            factory.PdfConverter.OutputOverride = null;
        }

        Assert.Equal(before, await SnapshotAsync());
    }

    [Fact]
    [Trait("AC", "AC-15.1")]
    public async Task The_converter_runs_before_the_transaction_so_no_row_lock_is_held_while_it_works()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);
        string? sqlState = null;
        factory.PdfConverter.BeforeConvert = async () =>
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<CoreSuite.Modules.Hr.HrDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync();
            try
            {
                // NOWAIT fails at once when the publish already holds the document row.
                await db.Database.ExecuteSqlAsync($"SELECT id FROM hr.hs_documents WHERE id = {created.Id} FOR UPDATE NOWAIT");
            }
            catch (Npgsql.PostgresException postgres)
            {
                sqlState = postgres.SqlState;
            }
        };

        try
        {
            using var response = await PublishWordAsync(admin, created.Id, ContractTemplateKit.Docx());

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        finally
        {
            factory.PdfConverter.BeforeConvert = null;
        }

        Assert.Null(sqlState);
    }

    [Fact]
    [Trait("AC", "AC-15.13")]
    public async Task An_unknown_document_id_is_404_for_a_docx_publish_and_stores_nothing()
    {
        using var admin = await AdminAsync();
        var before = await SnapshotAsync();

        using var response = await PublishWordAsync(admin, Guid.NewGuid(), ContractTemplateKit.Docx());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(before, await SnapshotAsync());
    }

    [Fact]
    [Trait("AC", "AC-15.1")]
    public async Task An_inactive_document_refuses_a_docx_version_with_409_and_stores_nothing()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);
        (await HsDocumentKit.SetActiveAsync(admin, created.Id, false)).Dispose();
        var before = await SnapshotAsync();

        using var response = await PublishWordAsync(admin, created.Id, ContractTemplateKit.Docx());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(before, await SnapshotAsync());
    }

    [Fact]
    [Trait("AC", "AC-15.1")]
    public async Task A_file_named_only_docx_is_stored_as_document_pdf()
    {
        using var admin = await AdminAsync();

        using var response = await PostWordAsync(admin, ContractTemplateKit.Docx(), fileName: ".docx");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("document.pdf", (await response.Content.ReadFromJsonAsync<HsDocumentResponse>())!.CurrentDocument.OriginalFileName);
    }

    [Fact]
    [Trait("AC", "AC-15.13")]
    public async Task A_docx_publish_to_an_unknown_document_never_reaches_the_converter()
    {
        using var admin = await AdminAsync();
        var received = factory.PdfConverter.Received.Count;

        using var response = await PublishWordAsync(admin, Guid.NewGuid(), ContractTemplateKit.Docx());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(received, factory.PdfConverter.Received.Count);
    }

    [Fact]
    [Trait("AC", "AC-15.1")]
    public async Task A_docx_publish_to_an_inactive_document_never_reaches_the_converter()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);
        (await HsDocumentKit.SetActiveAsync(admin, created.Id, false)).Dispose();
        var received = factory.PdfConverter.Received.Count;

        using var response = await PublishWordAsync(admin, created.Id, ContractTemplateKit.Docx());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(received, factory.PdfConverter.Received.Count);
    }

    [Fact]
    [Trait("AC", "AC-15.7")]
    public async Task A_docx_publish_to_a_mandatory_document_without_a_quiz_never_reaches_the_converter()
    {
        using var admin = await AdminAsync();
        var created = await CreateHsOkAsync(admin);
        var received = factory.PdfConverter.Received.Count;

        using var response = await PublishWordAsync(admin, created.Id, ContractTemplateKit.Docx(), quiz: null);

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "quiz", "A mandatory document needs a quiz.");
        Assert.Equal(received, factory.PdfConverter.Received.Count);
    }

    private static async Task AssertBadGatewayAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Contains("could not be converted to PDF", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }
}
