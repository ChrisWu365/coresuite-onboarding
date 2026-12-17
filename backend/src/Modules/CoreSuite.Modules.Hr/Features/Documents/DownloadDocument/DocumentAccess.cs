using CoreSuite.Modules.Hr.Documents;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features.Documents.DownloadDocument;

/// <summary>
/// Which permissions a file needs, by what kind of file it is (AC-31.12). An agreement states the pay rate, so it also needs
/// <c>pay.read</c> whoever owns it; a contract template file and an H&amp;S document, owned by no candidate or employee, need only their own
/// read permission; every other file is personal data.
/// </summary>
internal static class DocumentAccess
{
    /// <summary>The permissions to read an unknown file's existence: anyone who may read every kind of file may be told 404.</summary>
    private static readonly PermissionKey[] EveryKind =
        [PermissionKey.SensitiveDataRead, PermissionKey.PayRead, PermissionKey.ContractTemplatesRead, PermissionKey.HsRead];

    public static IReadOnlyList<PermissionKey> Needs(short documentTypeId, bool hasOwner) => documentTypeId switch
    {
        DocumentTypeIds.EmploymentContracts or DocumentTypeIds.SignedContracts => [PermissionKey.SensitiveDataRead, PermissionKey.PayRead],
        DocumentTypeIds.ContractTemplates when !hasOwner => [PermissionKey.ContractTemplatesRead],
        DocumentTypeIds.HsDocs when !hasOwner => [PermissionKey.HsRead],
        _ => [PermissionKey.SensitiveDataRead],
    };

    /// <summary>True when the member may be told that a file does not exist.</summary>
    public static bool MayLearnItIsMissing(ICurrentMember member) => EveryKind.All(member.Has);
}
