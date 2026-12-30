using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>
/// A short marker of what a member may see and do in one company (slice 55): the app compares it to notice a change. It is a
/// hash, so it names no site; it is not a secret and gives no access.
/// </summary>
public static class AccessVersion
{
    public static string Of(string tenantId, IEnumerable<PermissionKey> permissions, bool siteLimited, IEnumerable<Guid> siteIds)
    {
        var held = string.Join(',', permissions.Select(PermissionNames.Of).Order(StringComparer.Ordinal));
        var text = $"{tenantId}|{held}|{(siteLimited ? "sites" : "all")}|{string.Join(',', siteIds.Order())}";
        return Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(text)).AsSpan(0, 12));
    }
}
