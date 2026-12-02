using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CoreSuite.SharedKernel;

/// <summary>
/// Binds an enum from its name only. The built-in binder also accepts the underlying number, including numbers
/// that match no member (<c>?status=99</c>), which would reach the handler as a value the domain does not have.
/// A missing or empty value leaves an optional parameter unset; anything else that is not a member name is a 400.
/// </summary>
public sealed class EnumNameModelBinder<TEnum> : IModelBinder
    where TEnum : struct, Enum
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        ArgumentNullException.ThrowIfNull(bindingContext);

        var value = bindingContext.ValueProvider.GetValue(bindingContext.ModelName).FirstValue;
        if (string.IsNullOrEmpty(value))
        {
            return Task.CompletedTask;
        }

        // Matched against the declared names, never parsed: Enum.TryParse would accept "1" and "99" as well.
        var name = Array.Find(Enum.GetNames<TEnum>(), candidate => string.Equals(candidate, value, StringComparison.OrdinalIgnoreCase));
        if (name is null)
        {
            bindingContext.ModelState.TryAddModelError(
                bindingContext.ModelName, $"The value '{value}' is not valid. Allowed values: {string.Join(", ", Enum.GetNames<TEnum>())}.");
            bindingContext.Result = ModelBindingResult.Failed();
        }
        else
        {
            bindingContext.Result = ModelBindingResult.Success(Enum.Parse<TEnum>(name));
        }

        return Task.CompletedTask;
    }
}
