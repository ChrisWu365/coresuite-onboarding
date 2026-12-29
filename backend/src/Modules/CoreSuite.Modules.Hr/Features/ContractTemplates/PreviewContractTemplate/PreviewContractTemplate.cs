using CoreSuite.Modules.Hr.ContractTemplates;
using CoreSuite.Modules.Hr.Features.Documents;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CoreSuite.Modules.Hr.Features.ContractTemplates.PreviewContractTemplate;

/// <summary>The multipart form of a dry run: the <c>.docx</c> in the <c>file</c> part. Nothing of it is kept.</summary>
public sealed class PreviewContractTemplateRequest
{
    [FromForm(Name = "file")]
    public IFormFile? File { get; init; }
}

public sealed class PreviewContractTemplateValidator : AbstractValidator<PreviewContractTemplateRequest>
{
    public PreviewContractTemplateValidator(OfficeParsing parsing) => RuleFor(request => request.File).DocxFile(parsing);
}

public sealed class PreviewContractTemplateHandler(IPdfConverter converter, OfficeParsing parsing)
{
    /// <summary>
    /// Merges the file with the fixed sample values and converts it to PDF. Stores nothing and writes no audit row, so
    /// there is no transaction and no database access here at all.
    /// </summary>
    /// <remarks>The request has passed <see cref="PreviewContractTemplateValidator"/>: the file is present and valid.</remarks>
    public async Task<Result<byte[]>> HandleAsync(PreviewContractTemplateRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request.File);
        if (await ContractTemplateFiles.InspectAsync(parsing, request.File, ct) is { } fileError)
        {
            return Result.Failure<byte[]>(fileError);
        }

        byte[] merged;
        try
        {
            await using var content = request.File.OpenReadStream();
            merged = await parsing.MergeAsync(content, MergeTags.Sample, ct);
        }
        catch (DocxUnreadableException)
        {
            return Result.Failure<byte[]>(ContractTemplateErrors.Unreadable);
        }

        try
        {
            return Result.Success(await converter.ConvertDocxToPdfAsync(merged, ct));
        }
        catch (PdfConversionException)
        {
            return Result.Failure<byte[]>(ContractTemplateErrors.ConverterUnavailable);
        }
    }
}
