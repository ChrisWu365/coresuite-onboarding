using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.Features.Contracts;
using CoreSuite.Modules.Hr.Documents;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.EmployeeTestKit;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Shared steps of the contract tests.</summary>
internal static class ContractKit
{
    public static string ContractsUrl(Guid employeeId) => $"{EmployeesUrl}/{employeeId}/contracts";

    public static string CancelUrl(Guid contractId) => $"/api/admin/contracts/{contractId}/cancel";

    public static string SendUrl(Guid contractId) => $"/api/admin/contracts/{contractId}/send";

    public static string SignedUrl(Guid contractId) => $"/api/admin/contracts/{contractId}/signed";

    public static async Task<HttpResponseMessage> SignAsync(
        HttpClient client, Guid contractId, byte[]? content, string fileName = "signed.pdf", string contentType = "application/pdf")
    {
        using var form = ContractForm(content, title: null, fileName, contentType);
        return await client.PostAsync(SignedUrl(contractId), form);
    }

    public static MultipartFormDataContent ContractForm(
        byte[]? content, string? title, string fileName = "agreement.pdf", string contentType = "application/pdf")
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

    public static async Task<HttpResponseMessage> PostContractAsync(
        HttpClient client, Guid employeeId, byte[]? content, string? title = "Employment agreement", string fileName = "agreement.pdf", string contentType = "application/pdf")
    {
        using var form = ContractForm(content, title, fileName, contentType);
        return await client.PostAsync(ContractsUrl(employeeId), form);
    }

    public static async Task<ContractResponse> CreateContractOkAsync(HttpClient admin, Guid employeeId, string title = "Employment agreement", byte[]? pdf = null)
    {
        using var response = await PostContractAsync(admin, employeeId, pdf ?? Pdf(), title);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ContractResponse>())!;
    }

    public static async Task<HttpResponseMessage> CancelAsync(HttpClient client, Guid contractId) =>
        await client.PostAsync(CancelUrl(contractId), content: null);

    public static async Task<HttpResponseMessage> SendAsync(HttpClient client, Guid contractId, DateOnly? expiresOn = null) =>
        await client.PostAsJsonAsync(SendUrl(contractId), new { expiresOn });

    public static Task<List<Contract>> ContractsOfAsync(this ApiFactory factory, Guid employeeId) =>
        factory.QueryAsync(db => db.Contracts.AsNoTracking().Where(row => row.EmployeeId == employeeId)
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id).ToListAsync());

    public static Task<List<AuditLog>> ContractAuditAsync(this ApiFactory factory, Guid contractId) =>
        factory.QueryAsync(db => db.AuditLogs.AsNoTracking()
            .Where(log => log.EntityType == AuditLog.ContractEntity && log.EntityId == contractId)
            .OrderBy(log => log.OccurredAt).ThenBy(log => log.Id).ToListAsync());

    /// <summary>
    /// Moves a contract to a status the endpoints of this cycle cannot reach, by firing the domain transitions on the
    /// loaded entity (so the row is one the production state machine can produce). Writes no audit rows.
    /// </summary>
    public static async Task MoveToAsync(this ApiFactory factory, ContractStatus status, Guid contractId)
    {
        var now = DateTimeOffset.UtcNow;
        var today = EmployeeSiteKit.NzToday();
        var contract = await factory.QueryAsync(db => db.Contracts.AsNoTracking().SingleAsync(row => row.Id == contractId));
        // Created before the transitions: a real signed PDF, so the row satisfies its own constraints.
        var signedId = status == ContractStatus.Signed
            ? await factory.AddSignedDocumentAsync(contract.EmployeeId!.Value, Pdf(1500), "signed.pdf")
            : Guid.Empty;
        await factory.QueryAsync(async db =>
        {
            var tracked = await db.Contracts.SingleAsync(row => row.Id == contractId);
            switch (status)
            {
                case ContractStatus.Sent:
                    tracked.Send(now, null);
                    break;
                case ContractStatus.Signed:
                    tracked.Send(now, null);
                    tracked.Sign(signedId, now);
                    break;
                case ContractStatus.Cancelled:
                    tracked.Cancel();
                    break;
                case ContractStatus.Expired:
                    tracked.Send(now.AddDays(-3), today.AddDays(-1));
                    tracked.Expire(today);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(status), status, "Not a status a test moves a contract to.");
            }

            return await db.SaveChangesAsync();
        });
    }

    /// <summary>Makes a contract <c>Sent</c> with a sign-by date that has passed, but not yet recorded as <c>Expired</c> (lazy expiry).</summary>
    public static async Task MoveToLapsedSentAsync(this ApiFactory factory, Guid contractId)
    {
        var now = DateTimeOffset.UtcNow;
        await factory.QueryAsync(async db =>
        {
            var tracked = await db.Contracts.SingleAsync(row => row.Id == contractId);
            tracked.Send(now.AddDays(-3), EmployeeSiteKit.NzToday().AddDays(-1));
            return await db.SaveChangesAsync();
        });
    }

    /// <summary>Stores a signed-contract PDF for the employee the way an upload would (encrypted file plus document row).</summary>
    public static async Task<Guid> AddSignedDocumentAsync(this ApiFactory factory, Guid employeeId, byte[] pdf, string fileName)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorageService>();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        await using var content = new MemoryStream(pdf);
        var storageKey = await storage.UploadAsync(content, fileName, "application/pdf", CancellationToken.None);
        var document = Document.ForEmployee(employeeId, DocumentTypeIds.SignedContracts, fileName, "application/pdf", pdf.Length, storageKey);
        db.Documents.Add(document);
        await db.SaveChangesAsync();
        return document.Id;
    }
}
