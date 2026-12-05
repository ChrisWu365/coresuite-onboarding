using System.Text.Json;
using Microsoft.AspNetCore.OpenApi;

namespace CoreSuite.Api;

/// <summary>
/// A nullable enum property (<c>ContractStatus?</c>) leaks "null" into the shared enum schema, which would make every
/// non-nullable use of the enum nullable in the generated client. The property's own nullability is still written
/// as a oneOf around the reference, so the null entry is removed from the enum itself.
/// </summary>
internal static class OpenApiEnumNullStripper
{
    public static OpenApiOptions StripNullFromEnums(this OpenApiOptions options)
    {
        options.AddSchemaTransformer((schema, _, _) =>
        {
            if (schema.Enum is { } values)
            {
                for (var i = values.Count - 1; i >= 0; i--)
                {
                    if (values[i] is null || values[i].GetValueKind() == JsonValueKind.Null)
                    {
                        values.RemoveAt(i);
                    }
                }
            }

            return Task.CompletedTask;
        });
        return options;
    }
}
