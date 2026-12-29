using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CoreSuite.IntegrationTests;

/// <summary>What is in the export of a company, and what is not.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class DataExportContentTests(ApiFactory factory)
{
    private const string Formula = "  =HYPERLINK(\"x\") Māori";

    [Fact]
    [Trait("AC", "AC-51.5")]
    [Trait("AC", "AC-51.8")]
    [Trait("AC", "AC-51.10")]
    public async Task Every_table_is_there_twice_with_the_same_rows_exact_in_json_and_safe_in_csv()
    {
        var (a, _) = await factory.TwoTenantsAsync();
        var company = await factory.NewExportCompanyAsync();
        using (var site = await company.Client.PostAsJsonAsync("/api/admin/sites", new { name = Formula, address = "Ōtāhuhu" }))
        {
            site.EnsureSuccessStatusCode();
        }

        using var working = TenantScopeKit.Working(company.TenantId);
        var employee = await factory.NewActiveEmployeeAsync(company.Client);

        var export = await factory.ExportAsync(company);

        var json = export.Rows("sites").Single();
        Assert.Equal(Formula.Trim(), json.GetProperty("name").GetString());
        var csv = export.Csv("sites");
        Assert.Equal(2, csv.Count);
        Assert.Equal("'" + Formula.Trim(), csv[1][csv[0].IndexOf("name")]);
        Assert.Equal("Ōtāhuhu", csv[1][csv[0].IndexOf("address")]);
        Assert.Equal(employee.Email, export.Rows("employees").Single().GetProperty("email").GetString());

        using var manifest = JsonDocument.Parse(export["manifest.json"]);
        var data = manifest.RootElement.GetProperty("data").EnumerateArray().ToList();
        Assert.Equal(export.Keys.Count(name => name.StartsWith("data/", StringComparison.Ordinal)), data.Count);
        foreach (var file in data)
        {
            var path = file.GetProperty("file").GetString()!;
            var table = Path.GetFileNameWithoutExtension(path);
            var columns = file.GetProperty("columns").EnumerateArray().Select(column => column.GetString()!).ToList();
            var records = export.Csv(table);
            Assert.Equal(columns, records[0]);
            Assert.Equal(file.GetProperty("rows").GetInt32(), records.Count - 1);
            var rows = export.Rows(table);
            Assert.Equal(records.Count - 1, rows.Count);
            Assert.All(rows, row => Assert.Equal(columns, row.EnumerateObject().Select(property => property.Name)));
            Assert.DoesNotContain("tenant_id", columns);
        }

        var readme = Encoding.UTF8.GetString(export["README.txt"]);
        Assert.Contains("apostrophe", readme, StringComparison.Ordinal);
        Assert.Contains("token_hash", readme, StringComparison.Ordinal);
        Assert.Contains("7 years", readme, StringComparison.Ordinal);
        Assert.NotEqual(a.TenantId, company.TenantId);
    }

    [Fact]
    [Trait("AC", "AC-51.6")]
    [Trait("AC", "AC-51.8")]
    public async Task Every_file_is_in_a_folder_per_person_and_the_manifest_gives_its_size_and_hash()
    {
        var company = await factory.NewExportCompanyAsync();
        using var working = TenantScopeKit.Working(company.TenantId);
        var employee = await factory.NewActiveEmployeeAsync(company.Client);
        var content = PortalTestKit.Pdf();
        for (var i = 0; i < 2; i++)
        {
            using var upload = await EmployeeUploadKit.PostEmployeeUploadAsync(company.Client, employee.Id, content, 6);
            upload.EnsureSuccessStatusCode();
        }

        var export = await factory.ExportAsync(company);

        var documents = export.Rows("documents");
        var paths = documents.Select(row => row.GetProperty("path").GetString()!).ToList();
        Assert.Equal(paths.Count, paths.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(paths, path => Assert.True(export.ContainsKey(path), path));
        Assert.Equal(2, paths.Count(path => path.StartsWith("files/employees/", StringComparison.Ordinal) && path.Contains("Qualifications - ", StringComparison.Ordinal)));
        using var manifest = JsonDocument.Parse(export["manifest.json"]);
        var files = manifest.RootElement.GetProperty("files").EnumerateArray().ToList();
        Assert.Equal(documents.Count, files.Count);
        foreach (var file in files)
        {
            var bytes = export[file.GetProperty("path").GetString()!];
            Assert.Equal(bytes.Length, file.GetProperty("size").GetInt64());
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), file.GetProperty("sha256").GetString());
        }
    }

    [Fact]
    [Trait("AC", "AC-51.7")]
    public async Task No_secret_and_nothing_of_the_other_company_is_in_any_byte_also_for_a_shared_person()
    {
        var (a, b) = await factory.TwoTenantsAsync();
        var company = await factory.NewExportCompanyAsync();
        // The same person works for this company and for A.
        await factory.AddMemberAsync(a.TenantId, company.Owner.Id);
        using var working = TenantScopeKit.Working(company.TenantId);
        var employee = await factory.NewActiveEmployeeAsync(company.Client);
        await PlatformNoteAsync(company.TenantId, "PLATFORM-NOTE-9431");

        var export = await factory.ExportAsync(company);

        var everything = string.Join('\n', export.Values.Select(Encoding.UTF8.GetString));
        foreach (var secret in await SecretsAsync(company, a.TenantId, b.TenantId))
        {
            Assert.DoesNotContain(secret, everything, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("PLATFORM-NOTE-9431", everything, StringComparison.Ordinal);
        Assert.DoesNotContain(a.EmployeeEmail, everything, StringComparison.Ordinal);
        Assert.Contains(employee.Email, everything, StringComparison.Ordinal);
        Assert.Contains(company.Owner.Email, everything, StringComparison.Ordinal);
    }

    private async Task PlatformNoteAsync(string tenantId, string note) => await factory.OwnerExecuteAsync(
        "INSERT INTO identity.audit_logs (id, user_id, action, occurred_at, tenant_id, note) VALUES "
        + $"(gen_random_uuid(), gen_random_uuid(), 'TenantSuspended', now(), '{tenantId}', '{note}') ");

    private async Task<List<string>> SecretsAsync(ExportCompany company, string otherA, string otherB)
    {
        var secrets = new List<string> { otherB, $"\"{otherA}\"" };
        Assert.NotEmpty(company.TenantId);
        foreach (var sql in new[]
        {
            "SELECT \"PasswordHash\" FROM identity.\"AspNetUsers\" WHERE \"PasswordHash\" IS NOT NULL",
            "SELECT \"SecurityStamp\" FROM identity.\"AspNetUsers\" WHERE \"SecurityStamp\" IS NOT NULL",
            "SELECT \"Value\" FROM identity.\"AspNetUserTokens\" WHERE length(\"Value\") > 8",
            "SELECT token_hash FROM identity.tenant_invitations",
            "SELECT token_hash FROM hr.candidates",
            "SELECT token_hash FROM hr.hs_links",
            "SELECT email_fingerprint FROM hr.employees WHERE email_fingerprint IS NOT NULL",
            "SELECT email_fingerprint FROM hr.candidates WHERE email_fingerprint IS NOT NULL",
            "SELECT storage_key FROM hr.documents",
            "SELECT email_ciphertext FROM (SELECT email AS email_ciphertext FROM hr.employees) e",
            $"SELECT id::text FROM hr.sites WHERE tenant_id = '{otherA}'",
        })
        {
            secrets.AddRange(await factory.OwnerStringsAsync(sql));
        }

        Assert.True(secrets.Count > 10);
        return secrets;
    }
}
