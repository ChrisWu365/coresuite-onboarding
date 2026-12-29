using System.Text.Json.Serialization;

namespace CoreSuite.Modules.Hr.Features.Employees.ListEmployees;

/// <summary>A dashboard task about employees; filtering by it lists the people that task counts.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<EmployeeTask>))]
public enum EmployeeTask
{
    VisaExpired,
    VisaExpiresSoon,
    LastDayPassed,
    ContractsAwaitingSignature,
    HsOutstanding,
    HsMissing,
    RightToWorkMissing,
}
