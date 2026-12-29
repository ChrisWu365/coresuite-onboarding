using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;

namespace CoreSuite.Modules.Hr.Features.ContractTemplates;

/// <summary>The checks of a template file beyond its package: its merge tags (AC-12.4 to AC-12.7). Shared by create, publish and preview.</summary>
internal static class ContractTemplateFiles
{
    /// <summary>The upload error of the file's tags (naming every offender), or null when the template is acceptable.</summary>
    public static async Task<Error?> InspectAsync(OfficeParsing parsing, IFormFile file, CancellationToken ct)
    {
        await using var content = file.OpenReadStream();
        try
        {
            return await parsing.CheckTagsAsync(content, ct);
        }
        catch (DocxUnreadableException)
        {
            // The package passed the upload rules but its XML is not what Word writes.
            return ContractTemplateErrors.Unreadable;
        }
    }
}
