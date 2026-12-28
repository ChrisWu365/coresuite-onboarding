using CoreSuite.Modules.Identity.Security;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Tenants;

/// <summary>
/// The history notes of a role (AC-35.13). With two names of the longest length and every permission the note stays within
/// the column (a unit test keeps it so). Stored names that the code no longer knows have no such limit, so a change that drops
/// them is cut at the column's length.
/// </summary>
public static class RoleHistory
{
    public static string Created(string name, IEnumerable<PermissionKey> permissions) => $"{name}: {string.Join(' ', Signed('+', permissions))}";

    // dropped: stored names without a permission in the code, which saving the role removes.
    public static string Changed(
        string oldName, IReadOnlySet<PermissionKey> before, string newName, IReadOnlySet<PermissionKey> after, IEnumerable<string>? dropped = null)
    {
        var changes = string.Join(
            ' ', Signed('+', after.Except(before)).Concat(Signed('-', before.Except(after))).Concat((dropped ?? []).Select(name => '-' + name)));
        var names = oldName == newName ? newName : $"{oldName} → {newName}";
        return changes.Length == 0 ? names : Cut($"{names}: {changes}");
    }

    private static IEnumerable<string> Signed(char sign, IEnumerable<PermissionKey> permissions) =>
        permissions.Order().Select(permission => sign + PermissionNames.Of(permission));

    // Never through the middle of a surrogate pair, which the database would refuse.
    private static string Cut(string note) =>
        note.Length <= AuditLog.NoteMaxLength
            ? note
            : note[..(char.IsHighSurrogate(note[AuditLog.NoteMaxLength - 1]) ? AuditLog.NoteMaxLength - 1 : AuditLog.NoteMaxLength)];
}
