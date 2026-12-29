using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr.Features.Employees.Import;
using CoreSuite.UnitTests;

namespace CoreSuite.IntegrationTests;

/// <summary>One row of a test file; <see cref="Cells"/> follow the order of the template's columns.</summary>
internal sealed record ImportPerson
{
    public string? Name { get; init; } = $"Person {Guid.NewGuid():N}";
    public string? Email { get; init; } = $"import-{Guid.NewGuid():N}@example.com";
    public string? Position { get; init; } = "Cleaner";
    public string? Start { get; init; } = "2024-05-13";
    public string? Phone { get; init; }
    public string? Born { get; init; }
    public string? Address { get; init; }
    public string? ContactName { get; init; }
    public string? ContactPhone { get; init; }
    public string? Relationship { get; init; }
    public string? Site { get; init; }
    public string? SiteStart { get; init; }

    public string?[] Cells => [Name, Email, Position, Start, Phone, Born, Address, ContactName, ContactPhone, Relationship, Site, SiteStart];
}

/// <summary>Shared steps of the spreadsheet import tests.</summary>
internal static class EmployeeImportKit
{
    public const string Url = "/api/admin/employees/import";
    public const string PreviewUrl = Url + "/preview";
    public const string ChangedMessage = "Something has changed since you checked this file. Check it again.";

    public static readonly string[] Headings =
    [
        "Full name", "Email", "Position", "Start date", "Phone", "Date of birth", "Address", "Emergency contact name",
        "Emergency contact phone", "Emergency contact relationship", "Site", "Site start date",
    ];

    public static string Unique(string prefix) => $"{prefix} {Guid.NewGuid():N}"[..(prefix.Length + 13)];

    public static byte[] Book(params ImportPerson[] people) => ImportWorkbooks.Book(
        ImportWorkbooks.Row(1, Headings) + string.Concat(people.Select((person, index) => ImportWorkbooks.Row(index + 2, person.Cells))));

    public static Task<HttpResponseMessage> PostPreviewAsync(HttpClient client, byte[] file) => PostAsync(client, PreviewUrl, file, null);

    public static Task<HttpResponseMessage> PostImportAsync(HttpClient client, byte[] file, string? hash) => PostAsync(client, Url, file, hash);

    public static async Task<EmployeeImportPreview> PreviewOkAsync(HttpClient client, byte[] file)
    {
        using var response = await PostPreviewAsync(client, file);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<EmployeeImportPreview>())!;
    }

    /// <summary>Preview, then import with its hash.</summary>
    public static async Task<EmployeeImportResult> ImportOkAsync(HttpClient client, byte[] file)
    {
        var preview = await PreviewOkAsync(client, file);
        using var response = await PostImportAsync(client, file, preview.PreviewHash);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<EmployeeImportResult>())!;
    }

    public static async Task AssertChangedAsync(HttpResponseMessage response)
    {
        Assert.True(response.StatusCode == HttpStatusCode.Conflict, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        Assert.Equal(ChangedMessage, await EmployeeSiteKit.ErrorAsync(response, "status"));
    }

    public static Task<int> EmployeesWithNameAsync(this ApiFactory factory, params string?[] names) =>
        factory.QueryAsync(db => Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(
            db.Employees.Where(employee => names.Contains(employee.FullName))));

    public static Task<Modules.Hr.Employees.Employee> ImportedAsync(this ApiFactory factory, ImportPerson person) =>
        factory.QueryAsync(db => Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync(
            Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AsNoTracking(db.Employees)
                .Where(employee => employee.FullName == person.Name)));

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string url, byte[] file, string? hash)
    {
        var content = new ByteArrayContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue(ImportWorkbooks.WorkbookType.Replace(".main+xml", "", StringComparison.Ordinal));
        using var form = new MultipartFormDataContent { { content, "file", "people.xlsx" } };
        if (hash is not null)
        {
            form.Add(new StringContent(hash), "previewHash");
        }

        return await client.PostAsync(url, form);
    }
}
