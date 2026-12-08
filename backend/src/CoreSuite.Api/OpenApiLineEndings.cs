using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace CoreSuite.Api;

/// <summary>
/// The compiler writes multi-line XML documentation with the build machine's newline, so the generated
/// openapi.json would differ between Windows (CRLF) and Linux (LF) and fail the CI drift check. LF everywhere.
/// </summary>
internal static class OpenApiLineEndings
{
    public static OpenApiOptions NormalizeNewlines(this OpenApiOptions options)
    {
        options.AddSchemaTransformer((schema, _, _) =>
        {
            schema.Description = Lf(schema.Description);
            return Task.CompletedTask;
        });
        options.AddOperationTransformer((operation, _, _) =>
        {
            operation.Summary = Lf(operation.Summary);
            operation.Description = Lf(operation.Description);
            // A form field's XML doc becomes the request body description (Slice 15, the H&S `quiz` field).
            if (operation.RequestBody is OpenApiRequestBody body)
            {
                body.Description = Lf(body.Description);
            }

            foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
            {
                parameter.Description = Lf(parameter.Description);
            }

            return Task.CompletedTask;
        });
        return options;
    }

    private static string? Lf(string? text) => text?.Replace("\r\n", "\n", StringComparison.Ordinal);
}
