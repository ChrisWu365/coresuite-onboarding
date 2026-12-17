using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.ContractTemplates;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.ContractTemplateKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>An administrator creating a contract template with version 1.</summary>
[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class ContractTemplateCreateTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    [Trait("AC", "AC-12.1")]
    public async Task A_valid_upload_creates_an_active_template_with_version_1_the_stored_file_and_an_audit_row()
    {
        using var admin = await AdminAsync();
        var docx = Docx("create");
        var title = $"  Casual agreement {Guid.NewGuid():N}  ";

        using var response = await PostTemplateAsync(admin, docx, title, @"C:\templates\Casual.DOCX");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<ContractTemplateResponse>())!;
        Assert.Equal(title.Trim(), body.Title);
        Assert.True(body.IsActive);
        Assert.Equal(1, body.LatestVersion);
        var row = await factory.TemplateRowAsync(body.Id);
        Assert.Equal((1, true), (row.CurrentVersion, row.IsActive));
        var version = Assert.Single(await factory.TemplateVersionsAsync(body.Id));
        Assert.Equal(1, version.Version);
        Assert.Equal(ApiFactory.AdminEmail, version.PublishedBy, ignoreCase: true);
        Assert.Equal(version.PublishedAt, body.LatestPublishedAt, TimeSpan.FromMilliseconds(1));
        var document = await factory.QueryAsync(db => db.Documents.AsNoTracking().SingleAsync(row => row.Id == version.DocumentId));
        Assert.Equal((DocumentTypeIds.ContractTemplates, DocxType, "Casual.DOCX", docx.Length), (document.DocumentTypeId, document.ContentType, document.OriginalFileName, (int)document.SizeBytes));
        Assert.Null(document.CandidateId);
        Assert.Null(document.EmployeeId);
        var audit = Assert.Single(await factory.TemplateAuditAsync(body.Id));
        Assert.Equal((ContractTemplateAuditActions.Created, "1"), (audit.Action, audit.Reason));
        Assert.Equal(docx, await admin.GetByteArrayAsync($"/api/admin/documents/{version.DocumentId}/content"));
    }

    [Fact]
    [Trait("AC", "AC-12.1")]
    public async Task A_missing_blank_or_201_character_title_is_a_400_on_title_and_stores_nothing()
    {
        using var admin = await AdminAsync();
        var before = await factory.SnapshotAsync();

        using var missing = await PostTemplateAsync(admin, Docx(), title: null);
        using var blank = await PostTemplateAsync(admin, Docx(), title: "   ");
        using var tooLong = await PostTemplateAsync(admin, Docx(), new string('a', 201));

        await AssertFieldErrorAsync(missing, HttpStatusCode.BadRequest, "title", "Title is required.");
        await AssertFieldErrorAsync(blank, HttpStatusCode.BadRequest, "title", "Title is required.");
        await AssertFieldErrorAsync(tooLong, HttpStatusCode.BadRequest, "title", "Title must be at most 200 characters.");
        Assert.Equal(before, await factory.SnapshotAsync());
    }

    [Fact]
    [Trait("AC", "AC-12.1")]
    public async Task A_title_of_200_characters_is_accepted()
    {
        using var admin = await AdminAsync();

        var created = await CreateOkAsync(admin, $"{Guid.NewGuid():N}".PadRight(200, 'x'));

        Assert.Equal(200, created.Title.Length);
    }

    [Fact]
    [Trait("AC", "AC-12.1")]
    public async Task A_title_that_differs_only_in_case_or_edge_spaces_is_a_409_on_title_and_stores_nothing()
    {
        using var admin = await AdminAsync();
        var title = $"Dup {Guid.NewGuid():N}";
        await CreateOkAsync(admin, title);
        var before = await factory.SnapshotAsync();

        using var response = await PostTemplateAsync(admin, Docx("other"), $"  {title.ToUpperInvariant()} ");

        await AssertFieldErrorAsync(response, HttpStatusCode.Conflict, "title", "A contract template with this title already exists.");
        Assert.Equal(before, await factory.SnapshotAsync());
    }

    [Fact]
    [Trait("AC", "AC-12.1")]
    public async Task A_missing_file_is_a_400_on_file()
    {
        using var admin = await AdminAsync();

        using var response = await PostTemplateAsync(admin, content: null);

        await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "file", "File is required.");
    }

    [Fact]
    [Trait("AC", "AC-12.1")]
    public async Task Create_does_not_need_the_pdf_converter()
    {
        using var admin = await AdminAsync();
        var converted = factory.PdfConverter.Received.Count;
        factory.PdfConverter.BeforeConvert = () => throw new InvalidOperationException("The converter must not be used.");
        try
        {
            await CreateOkAsync(admin);
        }
        finally
        {
            factory.PdfConverter.BeforeConvert = null;
        }

        Assert.Equal(converted, factory.PdfConverter.Received.Count);
    }

    [Fact]
    [Trait("AC", "AC-12.1")]
    public async Task The_template_document_type_is_seeded_and_not_offered_to_candidates_or_employee_uploads()
    {
        var type = await factory.QueryAsync(db => db.DocumentTypes.AsNoTracking().SingleAsync(row => row.Id == DocumentTypeIds.ContractTemplates));

        Assert.Equal("ContractTemplates", type.Code);
        Assert.DoesNotContain(DocumentTypeIds.ContractTemplates, DocumentTypeIds.All);
        Assert.DoesNotContain(DocumentTypeIds.ContractTemplates, DocumentTypeIds.AllowedForCandidates);
        Assert.DoesNotContain(DocumentTypeIds.ContractTemplates, DocumentTypeIds.AllowedForEmployees);
    }

    [Fact]
    [Trait("AC", "AC-12.1")]
    public async Task The_database_refuses_a_second_title_in_another_case()
    {
        using var admin = await AdminAsync();
        var created = await CreateOkAsync(admin, $"Index {Guid.NewGuid():N}");

        var exception = await Assert.ThrowsAnyAsync<Exception>(() => factory.QueryAsync(db => db.Database.ExecuteSqlAsync($"""
            INSERT INTO hr.contract_templates (id, tenant_id, title, is_active, current_version, created_at, updated_at)
            VALUES ({Guid.NewGuid()}, {DefaultTenant.Id}, {created.Title.ToUpperInvariant()}, true, 1, now(), now())
            """)));

        var postgres = Assert.IsType<Npgsql.PostgresException>(exception is Npgsql.PostgresException ? exception : exception.InnerException);
        Assert.Equal("ix_contract_templates_title_lower", postgres.ConstraintName);
    }

    [Fact]
    [Trait("AC", "AC-12.1")]
    public async Task A_duplicate_title_written_behind_the_handlers_back_is_answered_with_409_and_leaves_no_file()
    {
        using var admin = await AdminAsync();
        var title = $"Race {Guid.NewGuid():N}";
        var files = factory.StoredFiles();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.TenantDb();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // The uncommitted row is invisible to the handler's duplicate check, so the handler meets the unique index
        // and waits for this transaction; once it commits, the index refuses the handler's insert.
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO hr.contract_templates (id, tenant_id, title, is_active, current_version, created_at, updated_at)
            VALUES ({Guid.NewGuid()}, {DefaultTenant.Id}, {title}, true, 1, now(), now())
            """);

        var request = PostTemplateAsync(admin, Docx(), title);
        try
        {
            await BlockedRequest.WaitAsync(request, TimeSpan.FromSeconds(2));
            Assert.False(request.IsCompleted, "The create finished although an uncommitted row held the unique index entry.");
        }
        finally
        {
            await transaction.CommitAsync();
        }

        using var response = await request.WaitAsync(TimeSpan.FromSeconds(30));
        try
        {
            await AssertFieldErrorAsync(response, HttpStatusCode.Conflict, "title", "A contract template with this title already exists.");
            Assert.Equal(files, factory.StoredFiles());
            Assert.Equal(1, await factory.QueryAsync(d => d.ContractTemplates.CountAsync(row => row.Title == title)));
        }
        finally
        {
            // The raw row has no version; it must not linger in the shared database.
            await factory.QueryAsync(d => d.Database.ExecuteSqlAsync($"DELETE FROM hr.contract_templates WHERE title = {title}"));
        }
    }
}
