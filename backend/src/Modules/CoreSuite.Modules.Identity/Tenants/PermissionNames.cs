using System.Reflection;
using System.Text.Json.Serialization;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>
/// The wire name of each permission (<c>pay.read</c>), taken from <see cref="PermissionKey"/>'s own JSON names. Custom roles are
/// stored by this name, so renaming or removing an enum member never breaks a stored role.
/// </summary>
public static class PermissionNames
{
    private static readonly Dictionary<PermissionKey, string> Names = Enum.GetValues<PermissionKey>().ToDictionary(
        key => key, key => typeof(PermissionKey).GetField(key.ToString())!.GetCustomAttribute<JsonStringEnumMemberNameAttribute>()!.Name);

    private static readonly Dictionary<string, PermissionKey> Keys = Names.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);

    public static string Of(PermissionKey permission) => Names[permission];

    public static bool TryParse(string? name, out PermissionKey permission)
    {
        permission = default;
        return name is not null && Keys.TryGetValue(name, out permission);
    }
}
