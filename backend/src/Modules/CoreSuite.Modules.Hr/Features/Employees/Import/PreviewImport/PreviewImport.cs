using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.Employees.Import.PreviewImport;

/// <summary>The multipart form of a preview: the <c>file</c> part.</summary>
public sealed class PreviewImportRequest
{
    [FromForm(Name = "file")]
    public IFormFile? File { get; init; }
}

public sealed class PreviewImportValidator : AbstractValidator<PreviewImportRequest>
{
    public PreviewImportValidator() => RuleFor(request => request.File).SpreadsheetFile();
}

/// <summary>Says what importing the file would do; saves nothing.</summary>
public sealed class PreviewImportHandler(ImportPlanner planner)
{
    public async Task<Result<EmployeeImportPreview>> HandleAsync(PreviewImportRequest request, CancellationToken ct)
    {
        var content = await ImportContent.ReadAsync(request.File!, ct);
        var read = ImportSheet.Read(content);
        if (!read.IsSuccess)
        {
            return Result.Failure<EmployeeImportPreview>(read.Error);
        }

        var today = WorkCalendar.Today(DateTimeOffset.UtcNow);
        var plan = await planner.BuildAsync(read.Value, today, ct);
        return Result.Success(plan.Preview(content, today));
    }
}
