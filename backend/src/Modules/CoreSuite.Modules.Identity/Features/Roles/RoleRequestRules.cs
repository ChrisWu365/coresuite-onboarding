using System.Globalization;
using System.Text;
using CoreSuite.Modules.Identity.Tenants;
using FluentValidation;

namespace CoreSuite.Modules.Identity.Features.Roles;

/// <summary>The rules of the fields that creating and editing a role share.</summary>
internal static class RoleRequestRules
{
    public static void RoleName<TRoleRequest>(this IRuleBuilderInitial<TRoleRequest, string> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Name is required.")
            // Checked before trimming: the name goes into the invitation email, where a line break must never arrive (AC-35.23).
            .Must(name => !name.EnumerateRunes().Any(IsControl)).WithMessage("Name cannot contain line breaks or invisible characters.")
            .Must(name => name.Trim().Length <= TenantRole.NameMaxLength).WithMessage($"Name must be at most {TenantRole.NameMaxLength} characters.");

    public static void RolePermissionNames<TRoleRequest>(this IRuleBuilderInitial<TRoleRequest, IReadOnlyList<string>> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Choose at least one permission.")
            .Must(names => names.All(name => PermissionNames.TryParse(name, out _))).WithMessage("Unknown permission.");

    // Format characters are invisible and can reorder the text around them (a right-to-left override) or make two names look
    // alike (a zero-width space). Runes, not chars: some of them lie outside the basic plane.
    private static bool IsControl(Rune character) =>
        Rune.GetUnicodeCategory(character)
            is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
}
