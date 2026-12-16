using Finbuckle.MultiTenant.Abstractions;
using OpenTelemetry;
using OpenTelemetry.Logs;

namespace CoreSuite.Api.Observability;

/// <summary>
/// Adds <c>tenant.id</c> to every log entry written while a request has a tenant (AC-29.37). The id only, never the name:
/// a company name is personal enough to keep out of the logs. Scopes stay off, so this is how the id reaches Loki.
/// </summary>
public sealed class TenantLogProcessor(IServiceProvider services) : BaseProcessor<LogRecord>
{
    // Resolved on first use: a host that registers no tenancy (the observability unit tests) simply has no tenant to add.
    private readonly Lazy<IMultiTenantContextAccessor?> _accessor = new(() => services.GetService<IMultiTenantContextAccessor>());

    public const string AttributeName = "tenant.id";

    public override void OnEnd(LogRecord data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var id = _accessor.Value?.MultiTenantContext?.TenantInfo?.Id;
        if (!string.IsNullOrEmpty(id))
        {
            var attributes = new List<KeyValuePair<string, object?>>(data.Attributes ?? []) { new(AttributeName, id) };
            data.Attributes = attributes;
        }
    }
}
