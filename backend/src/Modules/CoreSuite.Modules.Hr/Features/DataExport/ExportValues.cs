using System.Text.Json;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.DataExport;

/// <summary>A value of a cell as JSON.</summary>
internal static class ExportValues
{
    public static void Write(Utf8JsonWriter writer, object? value)
    {
        switch (value)
        {
            case null:
                writer.WriteNullValue();
                break;
            case ExportJson json:
                writer.WriteRawValue(json.Text);
                break;
            case DateTimeOffset time:
                writer.WriteStringValue(time.ToUniversalTime());
                break;
            case Enum name:
                writer.WriteStringValue(name.ToString());
                break;
            default:
                JsonSerializer.Serialize(writer, value, value.GetType());
                break;
        }
    }
}
