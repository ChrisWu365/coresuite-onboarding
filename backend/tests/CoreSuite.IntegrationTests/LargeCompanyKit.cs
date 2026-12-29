using System.Security.Cryptography;
using CoreSuite.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.IntegrationTests;

/// <summary>A company of a given size with real files, for the speed tests.</summary>
internal static class LargeCompanyKit
{
    private const int FileBytes = 4 * 1024;

    public static async Task<ExportCompany> NewLargeCompanyAsync(this ApiFactory factory, int current, int former, int files)
    {
        var company = await factory.NewExportCompanyAsync();
        await factory.SeedCompanyAsync(company.TenantId, current, former, applicants: 0);
        var storage = factory.Services.GetRequiredService<IFileStorageService>();
        var keys = new string[files];
        var content = RandomNumberGenerator.GetBytes(FileBytes);
        for (var i = 0; i < files; i++)
        {
            keys[i] = await storage.UploadAsync(new MemoryStream(content), "x.pdf", "application/pdf", default);
        }

        await using var owner = await factory.OpenOwnerAsync();
        await RowSecurityKit.ExecuteAsync(owner, $"""
            WITH people AS (SELECT id, row_number() OVER (ORDER BY id) - 1 AS n, count(*) OVER () AS total FROM hr.employees WHERE tenant_id = '{company.TenantId}')
            INSERT INTO hr.documents (id, document_type_id, employee_id, original_file_name, content_type, size_bytes, storage_key,
                                      created_at, created_by, updated_at, updated_by, tenant_id)
            SELECT gen_random_uuid(), 7, people.id, 'scan.pdf', 'application/pdf', {FileBytes}, file.key, now(), 'test', now(), 'test', '{company.TenantId}'
            FROM unnest(@keys) WITH ORDINALITY AS file(key, n) JOIN people ON people.n = (file.n - 1) % people.total
            """, ("keys", keys));
        return company;
    }
}
