using System.Text.Json.Serialization;

namespace CoreSuite.Modules.Hr.Employees;

/// <summary>
/// Lifecycle of an employee. Serialized by name in JSON and stored by name in the database. An employee starts
/// in the only value there is so far; the state machine arrives together with the first transition.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<LifecycleStatus>))]
public enum LifecycleStatus
{
    OnboardingInProgress,
}
