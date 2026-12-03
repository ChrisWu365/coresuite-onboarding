using CoreSuite.Modules.Hr.Documents;
using Microsoft.EntityFrameworkCore;
using static CoreSuite.IntegrationTests.EmployeeTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the employee document upload tests.</summary>
internal static class EmployeeUploadKit
{
    public static async Task<HttpResponseMessage> PostEmployeeUploadAsync(
        HttpClient client, Guid employeeId, byte[] content, short? documentTypeId, string fileName = "passport.pdf", string contentType = "application/pdf")
    {
        using var form = PortalTestKit.UploadForm(content, documentTypeId, fileName, contentType);
        return await client.PostAsync($"{EmployeesUrl}/{employeeId}/documents", form);
    }

    /// <summary>All document rows owned by the employee, oldest first.</summary>
    public static Task<List<Document>> EmployeeDocumentsAsync(this ApiFactory factory, Guid employeeId) =>
        factory.QueryAsync(db => db.Documents.AsNoTracking()
            .Where(document => document.EmployeeId == employeeId)
            .OrderBy(document => document.CreatedAt).ThenBy(document => document.Id).ToListAsync());
}
