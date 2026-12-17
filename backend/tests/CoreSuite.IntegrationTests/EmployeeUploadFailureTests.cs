using CoreSuite.Modules.Hr.Documents;
using CoreSuite.Modules.Hr.Features.Employees.UploadEmployeeDocument;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>An employee upload whose database save fails must not leave its file in storage.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class EmployeeUploadFailureTests(ApiFactory factory)
{
    [Fact]
    public async Task A_failing_save_removes_the_stored_file_and_leaves_no_row_or_audit_entry()
    {
        using var admin = await factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);
        var employee = await factory.NewEmployeeAsync(admin);
        var filesBefore = factory.StoredFiles();
        var rowsBefore = (await factory.EmployeeDocumentsAsync(employee.Id)).Count;
        await using var scope = factory.Services.CreateAsyncScope();
        scope.TenantDb();
        // An actor wider than audit_logs.actor (100 characters): the database refuses the audit row, so the save fails
        // after the file has been stored.
        var handler = ActivatorUtilities.CreateInstance<UploadEmployeeDocumentHandler>(scope.ServiceProvider, new FakeUser(new string('a', 101)));
        var pdf = Pdf();
        using var content = new MemoryStream(pdf);
        var file = new FormFile(content, 0, pdf.Length, "file", "scan.pdf") { Headers = new HeaderDictionary(), ContentType = "application/pdf" };
        var request = new UploadEmployeeDocumentRequest { File = file, DocumentTypeId = DocumentTypeIds.IdDocs };

        await Assert.ThrowsAsync<DbUpdateException>(() => handler.HandleAsync(employee.Id, request, CancellationToken.None));

        Assert.Equal(filesBefore, factory.StoredFiles());
        Assert.Equal(rowsBefore, (await factory.EmployeeDocumentsAsync(employee.Id)).Count);
        Assert.Empty(await factory.EmployeeAuditAsync(employee.Id));
    }

    private sealed class FakeUser(string userId) : ICurrentUser
    {
        public string? UserId => userId;

        public string? Email => null;
    }
}
