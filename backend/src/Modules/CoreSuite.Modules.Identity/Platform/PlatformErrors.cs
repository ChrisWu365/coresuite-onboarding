using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Identity.Platform;

/// <summary>Why a platform request is refused. The messages are for the operator.</summary>
public static class PlatformErrors
{
    public static readonly Error Forbidden = new(
        ErrorKind.Forbidden, PlatformControllerBase.ForbiddenReason, "This account is not a platform administrator.");

    public static readonly Error TenantNotFound = new(
        ErrorKind.NotFound, "tenant_not_found", "That company was not found.");

    public static readonly Error NameInUse = new(
        ErrorKind.Validation, "name_in_use", "Another company already has this name.", "name");

    public static readonly Error ExpiryInPast = new(
        ErrorKind.Validation, "expiry_in_past", "The last day with access cannot be before today.", "expiresOn");

    /// <summary>The version in the request is not the tenant's current one: someone else changed it first (AC-34.13).</summary>
    public static readonly Error TenantStale = new(
        ErrorKind.Conflict, "tenant_stale", "Someone else changed this company. Reload it and try again.", "version",
        new Dictionary<string, object?> { [ResultControllerBase.ReasonExtension] = "tenant_stale" });

    /// <summary>A replacement Owner is invited only with a reason, which the history keeps (AC-34.17).</summary>
    public static readonly Error ReasonRequired = new(
        ErrorKind.Validation, "reason_required", "Give a reason for inviting a replacement Owner.", "reason");

    /// <summary>The user is no member of this company, or does not exist: the platform page lists members only (AC-34.24).</summary>
    public static readonly Error MemberNotFound = new(
        ErrorKind.NotFound, "member_not_found", "That person is not a member of this company.");

    public static readonly Error ResetOwnAccount = new(
        ErrorKind.Conflict, "reset_own_account", "You cannot reset your own account here. Use the documented step on the server.", "status",
        new Dictionary<string, object?> { [ResultControllerBase.ReasonExtension] = "reset_own_account" });

    /// <summary>Nothing to reset (or someone reset it a moment ago).</summary>
    public static readonly Error TwoFactorNotSetUp = new(
        ErrorKind.Conflict, "two_factor_not_set_up", "This person has no second sign-in step to reset.", "status",
        new Dictionary<string, object?> { [ResultControllerBase.ReasonExtension] = "two_factor_not_set_up" });

    public static readonly Error CompanyNameMismatch = new(
        ErrorKind.Validation, "company_name_mismatch", "That is not the company's name.", "companyName");

    public static readonly Error WrongCode = new(
        ErrorKind.Validation, "wrong_code", "That code is not correct or was already used.", "code");

    public static readonly Error AccountLocked = new(
        ErrorKind.Conflict, "account_locked", "Your account is locked after too many wrong codes. Try again later.", "status",
        new Dictionary<string, object?> { [ResultControllerBase.ReasonExtension] = "account_locked" });

    /// <summary>The company is waiting to be deleted: nothing of it can be changed (AC-60.3, AC-60.8).</summary>
    public static readonly Error TenantLeaving = new(
        ErrorKind.Conflict, "tenant_leaving", "This company is waiting to be deleted. Cancel the deletion first.", "status",
        new Dictionary<string, object?> { [ResultControllerBase.ReasonExtension] = "tenant_leaving" });

    public static readonly Error FirstCompany = new(
        ErrorKind.Conflict, "first_company", "The first company of the installation cannot be deleted.", "status",
        new Dictionary<string, object?> { [ResultControllerBase.ReasonExtension] = "first_company" });

    public static readonly Error NotLeaving = new(
        ErrorKind.Conflict, "not_leaving", "No deletion of this company is waiting.", "status",
        new Dictionary<string, object?> { [ResultControllerBase.ReasonExtension] = "not_leaving" });

    public static readonly Error TenantNotOpen = new(
        ErrorKind.Conflict, "tenant_not_open", "The company is suspended or expired. Reactivate it or change its last day first.", "email");

    public static readonly Error OwnerInvitationPending = new(
        ErrorKind.Conflict, "owner_invitation_pending", "An Owner invitation is already open. Resend it instead.", "email");

    public static readonly Error NoOwnerInvitation = new(
        ErrorKind.NotFound, "owner_invitation_not_found", "This company has no open Owner invitation.");

    /// <summary>The console shows this under its own title "The invitation email could not be sent", so it holds the reason only.</summary>
    public static Error EmailFailed(EmailFailureReason reason) =>
        new(ErrorKind.BadGateway, EmailFailures.CodeOf(reason), EmailFailures.DescribeForOperator(reason));
}
