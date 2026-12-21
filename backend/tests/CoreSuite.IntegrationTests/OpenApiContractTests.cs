using System.Text.Json;

namespace CoreSuite.IntegrationTests;

/// <summary>Parts of the OpenAPI document the frontend client generator depends on and that are easy to get wrong.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class OpenApiContractTests(ApiFactory factory)
{
    private async Task<JsonElement> DocumentAsync()
    {
        using var client = factory.CreateClient();
        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json"));
        return document.RootElement.Clone();
    }

    private static JsonElement Resolve(JsonElement root, JsonElement schema)
    {
        if (!schema.TryGetProperty("$ref", out var reference))
        {
            return schema;
        }

        var name = reference.GetString()!["#/components/schemas/".Length..];
        return root.GetProperty("components").GetProperty("schemas").GetProperty(name);
    }

    // The generator follows controller discovery order, which differs between Windows and Linux, so the committed
    // openapi.json would fail CI's drift check after a build on the other system (run 50921354210).
    // Schemas are left out: the writer sorts them itself.
    [Fact]
    public async Task Document_lists_paths_and_tags_in_ordinal_order()
    {
        var root = await DocumentAsync();

        var paths = root.GetProperty("paths").EnumerateObject().Select(path => path.Name).ToList();
        var tags = root.GetProperty("tags").EnumerateArray().Select(tag => tag.GetProperty("name").GetString()!).ToList();

        Assert.Equal(paths.Order(StringComparer.Ordinal), paths);
        Assert.Equal(tags.Order(StringComparer.Ordinal), tags);
    }

    [Fact]
    public async Task Document_download_is_declared_as_a_binary_pdf_jpeg_png_or_docx_with_a_problem_details_404()
    {
        var root = await DocumentAsync();
        var responses = root.GetProperty("paths").GetProperty("/api/admin/documents/{id}/content").GetProperty("get").GetProperty("responses");

        // A right-to-work proof may be a photo and a contract template is a Word file, so the download declares every format an upload may have.
        var ok = responses.GetProperty("200").GetProperty("content").EnumerateObject().ToList();
        Assert.Equal(["application/pdf", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "image/jpeg", "image/png"], ok.Select(content => content.Name).Order(StringComparer.Ordinal));
        foreach (var content in ok)
        {
            var file = Resolve(root, content.Value.GetProperty("schema"));
            Assert.Equal("string", file.GetProperty("type").GetString());
            Assert.Equal("binary", file.GetProperty("format").GetString());
        }

        var notFound = responses.GetProperty("404").GetProperty("content").EnumerateObject().ToList();
        Assert.NotEmpty(notFound);
        Assert.All(notFound, content =>
            Assert.Equal("#/components/schemas/ProblemDetails", content.Value.GetProperty("schema").GetProperty("$ref").GetString()));
    }

    [Theory]
    [InlineData("/api/public/candidates/{token}/documents")]
    [InlineData("/api/admin/candidates/{id}/documents")]
    public async Task Candidate_upload_is_declared_as_multipart_with_file_and_documentTypeId(string path)
    {
        var root = await DocumentAsync();
        var body = root.GetProperty("paths").GetProperty(path).GetProperty("post")
            .GetProperty("requestBody").GetProperty("content");

        var form = Assert.Single(body.EnumerateObject());
        Assert.Equal("multipart/form-data", form.Name);
        var properties = form.Value.GetProperty("schema").GetProperty("properties");
        Assert.Equal("binary", Resolve(root, properties.GetProperty("file")).GetProperty("format").GetString());
        Assert.True(properties.TryGetProperty("documentTypeId", out _));
    }
}
