using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.Modules.Hr.Features.Employees.Import;

/// <summary>The checks of the uploaded <c>file</c> part, before its content is read.</summary>
internal static class ImportFileRules
{
    public static void SpreadsheetFile<T>(this IRuleBuilderInitial<T, IFormFile?> rule) => rule
        .Cascade(CascadeMode.Stop)
        .NotNull().WithMessage("Choose a spreadsheet file.")
        .Must(file => file!.Length > 0).WithMessage("The file is empty. Choose the spreadsheet with your employees.")
        .Must(file => file!.Length <= ImportLimits.MaxFileBytes).WithMessage(ImportErrors.FileTooLarge.Message);
}

/// <summary>
/// Answers an upload over the request limit with the same <c>400</c> under <c>file</c> as the rule above. Left to the framework
/// it is an error under no field. The form is read here, after the limits of the action are in place and before model binding.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class ImportUploadLimitAttribute : Attribute, IAsyncResourceFilter
{
    private const string NotUploaded = "The file could not be uploaded. It must be an .xlsx file of at most 2 MB.";

    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        if (request.ContentLength > ImportLimits.MaxRequestBytes)
        {
            Refuse(context, ImportErrors.FileTooLarge.Message);
            return;
        }

        if (request.HasFormContentType)
        {
            try
            {
                await request.ReadFormAsync(context.HttpContext.RequestAborted);
            }
            // A request without a declared length only fails while it is read, and so does a body cut off before its end.
            catch (Exception exception) when (IsBrokenUpload(exception, context.HttpContext.RequestAborted))
            {
                Refuse(context, NotUploaded);
                return;
            }
        }

        await next();
    }

    // An IOException with the client gone is not the file's fault; BadHttpRequestException is one too, and keeps its own status.
    private static bool IsBrokenUpload(Exception exception, CancellationToken aborted) => exception switch
    {
        BadHttpRequestException bad => bad.StatusCode == StatusCodes.Status413PayloadTooLarge,
        IOException => !aborted.IsCancellationRequested,
        _ => exception is InvalidDataException,
    };

    private static void Refuse(ResourceExecutingContext context, string message)
    {
        var errors = new ModelStateDictionary();
        errors.AddModelError("file", message);
        var factory = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        context.Result = new BadRequestObjectResult(factory.CreateValidationProblemDetails(context.HttpContext, errors));
    }
}
