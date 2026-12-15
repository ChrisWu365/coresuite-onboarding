using System.Linq.Expressions;

namespace CoreSuite.Modules.Hr.Employees;

/// <summary>
/// The one definition of "this assignment counts as active on a day". <c>IsActive</c> only means "not yet closed": a
/// scheduled end date keeps the row open through that day and nothing writes the row when the day passes (like a
/// contract expiring), so every read derives the answer for its own day instead of trusting the flag.
/// </summary>
public sealed partial class EmployeeSite
{
    private static readonly Expression<Func<EmployeeSite, DateOnly, bool>> Rule =
        (row, day) => row.IsActive && (row.EndDate == null || row.EndDate >= day);

    // Compiled once from the same expression, so the in-memory answer can never differ from the query's.
    private static readonly Func<EmployeeSite, DateOnly, bool> CompiledRule = Rule.Compile();

    /// <summary>The rule as a query filter; <paramref name="day"/> is the Pacific/Auckland calendar day of the request.</summary>
    public static Expression<Func<EmployeeSite, bool>> ActiveOn(DateOnly day) =>
        Expression.Lambda<Func<EmployeeSite, bool>>(
            new ParameterReplacer(Rule.Parameters[1], Expression.Constant(day)).Visit(Rule.Body), Rule.Parameters[0]);

    public bool IsActiveOn(DateOnly day) => CompiledRule(this, day);

    private sealed class ParameterReplacer(ParameterExpression parameter, Expression replacement) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == parameter ? replacement : node;
    }
}
