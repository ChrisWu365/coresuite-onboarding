using Microsoft.AspNetCore.Http;

namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>The uploaded file in memory; it is never stored (AC-54.19).</summary>
internal static class ImportContent
{
    public static async Task<byte[]> ReadAsync(IFormFile file, CancellationToken ct)
    {
        using var content = new MemoryStream((int)file.Length);
        await file.CopyToAsync(content, ct);
        return content.ToArray();
    }
}
