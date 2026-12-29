using CoreSuite.Modules.Hr.Employees;

namespace CoreSuite.Modules.Hr.Features.Employees;

public sealed record EmployeeResponse(
    Guid Id,
    Guid? CandidateId,
    string FullName,
    string Email,
    string PositionTitle,
    LifecycleStatus LifecycleStatus,
    DateTimeOffset CreatedAt)
{
    internal static EmployeeResponse From(Employee employee) => new(
        employee.Id,
        employee.CandidateId,
        employee.FullName,
        employee.Email,
        employee.PositionTitle,
        employee.LifecycleStatus,
        employee.CreatedAt);
}
