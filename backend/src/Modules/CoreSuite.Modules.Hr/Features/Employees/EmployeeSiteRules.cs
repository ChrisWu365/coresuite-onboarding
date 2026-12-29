using CoreSuite.Modules.Hr.Employees;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.Employees;

/// <summary>The request rules of a site assignment, for one person or many.</summary>
public static class EmployeeSiteRules
{
    public static void AssignedSite<T>(this IRuleBuilder<T, Guid> rule) =>
        rule.NotEmpty().WithMessage("Site is required.");

    public static void RoleAtSite<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(EmployeeSite.RoleMaxLength)
            .WithMessage($"Role must be at most {EmployeeSite.RoleMaxLength} characters.");

    // A missing date binds to the default value.
    public static void AssignmentStart<T>(this IRuleBuilder<T, DateOnly> rule) =>
        rule.NotEqual(default(DateOnly)).WithMessage("Start date is required.");
}
