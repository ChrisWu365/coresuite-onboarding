using CoreSuite.Modules.Hr.Auditing;
using CoreSuite.Modules.Hr.Contracts;
using CoreSuite.Modules.Hr.EmailTemplates;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoreSuite.Modules.Hr.Features.Contracts.SendContract;

/// <summary>Body of the send action.</summary>
/// <param name="ExpiresOn">The last day (New Zealand date) the employee may sign; must be after today. Empty: the contract never expires.</param>
public sealed record SendContractRequest(DateOnly? ExpiresOn);

public sealed partial class SendContractHandler(
    HrDbContext db, ICurrentUser currentUser, IFileStorageService storage, IEmailSender emailSender, TenantMail tenantMail, ILogger<SendContractHandler> logger)
{
    /// <summary>Emails the unsigned PDF to the employee and marks a <c>ReadyToSend</c> contract <c>Sent</c>.</summary>
    public async Task<Result<ContractResponse>> HandleAsync(Guid id, SendContractRequest request, CancellationToken ct)
    {
        var actor = currentUser.RequireUserId();

        // The row lock is held across the email on purpose: a concurrent cancel (or send) waits, then meets the
        // status this request left, so the employee is emailed at most once and never for a contract cancelled first.
        // The cost is a request that waits up to the Resend timeout (10 s), and an admin action is rare enough for that.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockContractByIdAsync(id, ct) is not { } contract)
        {
            return Result.Failure<ContractResponse>(ContractErrors.NotFound);
        }

        var now = DateTimeOffset.UtcNow;
        if (await db.ExpireIfLapsedAsync(contract, transaction, actor, now, ct))
        {
            return Result.Failure<ContractResponse>(ContractErrors.Expired);
        }

        try
        {
            contract.EnsureCanSend(now, request.ExpiresOn);
        }
        catch (DomainException exception)
        {
            return Result.Failure<ContractResponse>(exception.Error);
        }

        var recipient = await db.Employees.AsNoTracking()
            .Where(employee => employee.Id == contract.EmployeeId).Select(employee => new { employee.Email, employee.FullName }).SingleAsync(ct);
        var email = await tenantMail.RenderAsync(EmailTemplateKey.ContractNotification, Values(contract, recipient.FullName, request.ExpiresOn), ct);
        var document = await db.Documents.AsNoTracking().SingleAsync(row => row.Id == contract.UnsignedDocumentId, ct);
        await using var content = await storage.GetStreamAsync(document.StorageKey, ct);
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);

        try
        {
            await emailSender.SendAsync(
                nameof(EmailTemplateKey.ContractNotification), recipient.Email, email.Subject!, email.Body, ct,
                [new EmailAttachment(document.OriginalFileName, buffer.ToArray())], await tenantMail.IdentityAsync(ct));
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            // Leaving without a commit rolls back: the contract stays ReadyToSend and can be sent again.
            // The address is not in the entry: a provider's error can repeat it, and it is encrypted at rest.
            LogNotSent(contract.Id, EmailFailures.LogDetails(exception));
            return Result.Failure<ContractResponse>(ContractErrors.EmailFailed(EmailFailures.ReasonOf(exception)));
        }

        var from = contract.Status;
        contract.Send(now, request.ExpiresOn);
        db.AddContractTransition(contract, ContractAuditActions.Sent, from, actor, now);
        await db.SaveChangesAsync(ct);
        // Not cancellable: the email is out, so abandoning the commit would leave the outcome unknown.
        await transaction.CommitAsync(CancellationToken.None);
        return Result.Success(await db.ToResponseAsync(contract, now, ct));
    }

    private static Dictionary<string, string> Values(Contract contract, string fullName, DateOnly? expiresOn) => new()
    {
        ["Name"] = fullName,
        ["ContractTitle"] = contract.Title,
        // An empty value leaves the template's own blank line; the finished email drops trailing blank lines.
        ["Deadline"] = expiresOn is { } date ? $"Please return it signed by {date:d MMMM yyyy}." : string.Empty,
    };

    [LoggerMessage(Level = LogLevel.Warning, Message = "Contract {ContractId} was not emailed ({Failure}).")]
    private partial void LogNotSent(Guid contractId, string failure);
}
