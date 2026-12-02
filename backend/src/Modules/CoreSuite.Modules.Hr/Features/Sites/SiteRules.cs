using CoreSuite.Modules.Hr.Sites;
using CoreSuite.SharedKernel;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoreSuite.Modules.Hr.Features.Sites;

/// <summary>Rules shared by the create and update slices, which accept the same fields.</summary>
internal static class SiteRules
{
    public static void SiteName<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("Name is required.")
            .MaximumLength(Site.NameMaxLength).WithMessage($"Name must be at most {Site.NameMaxLength} characters.");

    public static void SiteAddress<T>(this IRuleBuilder<T, string> rule) =>
        rule.MaximumLength(Site.AddressMaxLength).WithMessage($"Address must be at most {Site.AddressMaxLength} characters.");

    /// <summary>Saves a new or renamed site, failing with <see cref="SiteErrors.DuplicateName"/> when the name is taken.</summary>
    public static async Task<Result<SiteResponse>> SaveWithUniqueNameAsync(this HrDbContext db, Site site, CancellationToken ct)
    {
        // The usual case is answered here without making PostgreSQL raise (and log) an error.
        var loweredName = site.Name.ToLowerInvariant();
        if (await db.Sites.AnyAsync(other => other.Id != site.Id && other.Name.ToLower() == loweredName, ct))
        {
            return Result.Failure<SiteResponse>(SiteErrors.DuplicateName);
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: SiteConfiguration.UniqueNameIndex,
        })
        {
            // Two requests passed the check above at the same moment; the unique index let only one through.
            return Result.Failure<SiteResponse>(SiteErrors.DuplicateName);
        }

        return Result.Success(SiteResponse.From(site));
    }
}
