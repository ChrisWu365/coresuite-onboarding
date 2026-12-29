namespace CoreSuite.SharedKernel;

/// <summary>
/// Marks a member endpoint that still answers while the company is waiting to be deleted (slice 60, AC-60.6): the data export
/// only. Everything else is refused with 403 <c>tenant_leaving</c>. The download of an export (<see cref="TenantAccessMode.ExportTicket"/>)
/// counts as marked.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public sealed class OpenWhileLeavingAttribute : Attribute;
