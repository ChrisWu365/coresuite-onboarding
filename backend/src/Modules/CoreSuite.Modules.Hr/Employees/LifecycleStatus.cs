using System.Text.Json.Serialization;

namespace CoreSuite.Modules.Hr.Employees;

/// <summary>
/// Lifecycle of an employee. Serialized by name in JSON and stored by name in the database. An employee starts in
/// <c>OnboardingInProgress</c>; the state machine in <c>Employee.Lifecycle.cs</c> governs every move.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<LifecycleStatus>))]
public enum LifecycleStatus
{
    OnboardingInProgress,

    Active,

    OffboardingInProgress,

    Inactive,
}
