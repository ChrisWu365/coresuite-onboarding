using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace CoreSuite.Api;

/// <summary>
/// The generator lists paths and tags in the order it discovers the controllers, which follows the order the source
/// files are compiled in and differs between Windows and Linux (<c>Features/Me</c> before or after
/// <c>Features/Members</c>). The CI drift check would then fail on a document that only changed its order, so both
/// are sorted by ordinal name. Schemas need nothing: the writer sorts <c>components.schemas</c> itself.
/// </summary>
internal static class OpenApiStableOrder
{
    private static readonly IComparer<OpenApiTag> TagsByName =
        Comparer<OpenApiTag>.Create((x, y) => string.CompareOrdinal(x?.Name, y?.Name));

    public static OpenApiOptions SortByName(this OpenApiOptions options)
    {
        options.AddDocumentTransformer((document, _, _) =>
        {
            var paths = new OpenApiPaths();
            foreach (var (path, item) in document.Paths.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                paths.Add(path, item);
            }

            document.Paths = paths;

            if (document.Tags is { } tags)
            {
                document.Tags = new SortedSet<OpenApiTag>(tags, TagsByName);
            }

            return Task.CompletedTask;
        });
        return options;
    }
}
