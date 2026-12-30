using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace CoreSuite.Modules.Hr.Features.Search.GlobalSearch;

/// <summary>The order of the results of an area and the one statement that reads them with their numbers (slice 59).</summary>
internal static class SearchMatches
{
    private const int Shown = 5;

    // One row of the statement: a result and the numbers of its area.
    private sealed record Row<THit>(THit Hit, int Current, int Past);

    /// <summary>
    /// The first results of <paramref name="matches"/>: a word of <paramref name="nameColumn"/> starting with the text (or
    /// <paramref name="exact"/>), then another match in it, then the rest; current before past inside each, then by name.
    /// The numbers are subqueries of the same statement over the same matches, so they cannot disagree with the rows.
    /// </summary>
    public static async Task<SearchGroup<THit>> GroupAsync<TEntity, THit>(
        this IQueryable<TEntity> matches, string text, string nameColumn, Expression<Func<TEntity, bool>> isPast,
        Expression<Func<TEntity, THit>> toHit, CancellationToken ct, Expression<Func<TEntity, bool>>? exact = null)
        where TEntity : class
    {
        var (first, space, hyphen, apostrophe, quote, bracket) = ListSearch.WordStartsOf(text);
        Expression<Func<TEntity, bool>> wordStarts = entity =>
            EF.Functions.ILike(EF.Property<string>(entity, nameColumn), first, ListSearch.Escape)
            || EF.Functions.ILike(EF.Property<string>(entity, nameColumn), space, ListSearch.Escape)
            || EF.Functions.ILike(EF.Property<string>(entity, nameColumn), hyphen, ListSearch.Escape)
            || EF.Functions.ILike(EF.Property<string>(entity, nameColumn), apostrophe, ListSearch.Escape)
            || EF.Functions.ILike(EF.Property<string>(entity, nameColumn), quote, ListSearch.Escape)
            || EF.Functions.ILike(EF.Property<string>(entity, nameColumn), bracket, ListSearch.Escape);
        var best = exact is null ? wordStarts : Either(wordStarts, exact);
        var pattern = ListSearch.PatternOf(text);
        Expression<Func<TEntity, bool>> inName = entity =>
            EF.Functions.ILike(EF.Property<string>(entity, nameColumn), pattern, ListSearch.Escape);

        var past = matches.Where(isPast);
        var current = matches.Where(Expression.Lambda<Func<TEntity, bool>>(Expression.Not(isPast.Body), isPast.Parameters));
        var rows = await matches
            .OrderByDescending(best)
            .ThenByDescending(Either(best, inName))
            .ThenBy(isPast)
            .ThenBy(entity => EF.Functions.Collate(EF.Property<string>(entity, nameColumn), ListSearch.NameCollation))
            .ThenBy(entity => EF.Property<Guid>(entity, "Id"))
            .Select(toHit)
            .Select(hit => new Row<THit>(hit, current.Count(), past.Count()))
            .Take(Shown)
            .ToListAsync(ct);

        // No row means no match at all.
        return rows.Count == 0
            ? new SearchGroup<THit>([], 0, 0)
            : new SearchGroup<THit>([.. rows.Select(row => row.Hit)], rows[0].Current, rows[0].Past);
    }

    private static Expression<Func<T, bool>> Either<T>(Expression<Func<T, bool>> left, Expression<Func<T, bool>> right) =>
        Expression.Lambda<Func<T, bool>>(
            Expression.OrElse(left.Body, ReplacingExpressionVisitor.Replace(right.Parameters[0], left.Parameters[0], right.Body)),
            left.Parameters);
}
