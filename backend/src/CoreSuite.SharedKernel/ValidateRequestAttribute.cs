using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CoreSuite.SharedKernel;

/// <summary>
/// Runs the registered FluentValidation validator of every action argument before the action executes and
/// answers a failure with a 400 <see cref="ValidationProblemDetails"/>, so no handler ever sees an invalid request.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ValidateRequestAttribute : ActionFilterAttribute
{
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        // Collected apart from the action's own model state: binding a form leaves an entry per property there
        // ("DocumentTypeId"), and a key that differs only by case would be merged into it and lose its casing.
        var errors = new ModelStateDictionary();
        foreach (var argument in context.ActionArguments.Values.OfType<object>())
        {
            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (context.HttpContext.RequestServices.GetService(validatorType) is not IValidator validator)
            {
                continue;
            }

            var result = await validator.ValidateAsync(new ValidationContext<object>(argument), context.HttpContext.RequestAborted);
            foreach (var failure in result.Errors)
            {
                // Keys follow the JSON payload ("name", not "Name") so a client can attach each message to its field.
                errors.AddModelError(JsonNamingPolicy.CamelCase.ConvertName(failure.PropertyName), failure.ErrorMessage);
            }
        }

        if (!errors.IsValid && context.Controller is ControllerBase controller)
        {
            context.Result = controller.ValidationProblem(errors);
            return;
        }

        await next();
    }
}
