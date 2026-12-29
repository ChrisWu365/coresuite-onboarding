using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace CoreSuite.IntegrationTests;

/// <summary>The file itself is refused before anything reads it.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance), Trait("AC", "AC-54.5")]
public class EmployeeImportFileTests(ApiFactory factory)
{
    private const string Url = "/api/admin/employees/import";
    private const int TwoMegabytes = 2 * 1024 * 1024;
    private const string TooLarge = "The file must be at most 2 MB. Remove formatting and pictures, or split the list into two files.";

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Theory]
    [InlineData(Url)]
    [InlineData(Url + "/preview")]
    public async Task No_file_and_an_empty_file_are_400_under_file(string url)
    {
        using var admin = await AdminAsync();
        using var without = new MultipartFormDataContent { { new StringContent("abc"), "previewHash" } };

        using var missing = await admin.PostAsync(url, without);
        using var empty = await PostAsync(admin, url, []);

        await AssertFileErrorAsync(missing, "Choose a spreadsheet file.");
        await AssertFileErrorAsync(empty, "The file is empty. Choose the spreadsheet with your employees.");
    }

    // Just over the file limit the validator answers; past the request limit the framework would, under no field.
    [Theory]
    [InlineData(Url + "/preview", TwoMegabytes + 1, false)]
    [InlineData(Url + "/preview", TwoMegabytes + (64 * 1024) + 1, false)]
    [InlineData(Url + "/preview", 12 * 1024 * 1024, false)]
    [InlineData(Url + "/preview", TwoMegabytes + (200 * 1024), true)]
    [InlineData(Url, TwoMegabytes + 1, false)]
    [InlineData(Url, 12 * 1024 * 1024, false)]
    public async Task Every_size_over_2_MB_is_400_under_file(string url, int size, bool chunked)
    {
        using var admin = await AdminAsync();

        using var response = await PostAsync(admin, url, new byte[size], chunked);

        await AssertFileErrorAsync(response, chunked ? "The file could not be uploaded. It must be an .xlsx file of at most 2 MB." : TooLarge);
    }

    // Cut off before its closing boundary, as a broken client or proxy sends it.
    [Theory]
    [InlineData(Url)]
    [InlineData(Url + "/preview")]
    public async Task A_body_cut_off_before_its_closing_boundary_is_400_under_file(string url)
    {
        using var admin = await AdminAsync();
        using var content = new ByteArrayContent(
            "--cut\r\nContent-Disposition: form-data; name=\"file\"; filename=\"a.xlsx\"\r\n\r\nPK"u8.ToArray());
        content.Headers.TryAddWithoutValidation("Content-Type", "multipart/form-data; boundary=cut");

        using var response = await admin.PostAsync(url, content);

        await AssertFileErrorAsync(response, "The file could not be uploaded. It must be an .xlsx file of at most 2 MB.");
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string url, byte[] content, bool chunked = false)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        using var form = new MultipartFormDataContent { { file, "file", "people.xlsx" }, { new StringContent("abc"), "previewHash" } };
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = form };
        request.Headers.TransferEncodingChunked = chunked;
        return await client.SendAsync(request);
    }

    private static async Task AssertFileErrorAsync(HttpResponseMessage response, string message)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{response.StatusCode}: {body}");
        using var problem = JsonDocument.Parse(body);
        var error = Assert.Single(problem.RootElement.GetProperty("errors").EnumerateObject());
        Assert.Equal(("file", message), (error.Name, Assert.Single(error.Value.EnumerateArray()).GetString()));
    }
}
