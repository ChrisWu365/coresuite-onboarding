using System.Text.Json.Serialization;
using CoreSuite.Modules.Hr.Candidates;
using CoreSuite.SharedKernel;
using FluentValidation;

namespace CoreSuite.Modules.Hr.Features.CandidatePortal.SaveTaxAndBank;

/// <summary>Step 3: IRD number, IR330 tax code, KiwiSaver and the bank account the wages go to.</summary>
public sealed record SaveTaxAndBankRequest(
    string? IrdNumber,
    string? TaxCode,
    [property: JsonRequired] KiwiSaverStatus KiwiSaverStatus,
    decimal? KiwiSaverRate,
    string? BankAccount);

public sealed class SaveTaxAndBankValidator : AbstractValidator<SaveTaxAndBankRequest>
{
    public SaveTaxAndBankValidator() => this.AddChecks(request => Candidate.CheckTaxAndBank(
        request.IrdNumber, request.TaxCode, request.KiwiSaverStatus, request.KiwiSaverRate, request.BankAccount));
}

public sealed class SaveTaxAndBankHandler(PortalStepSaver saver)
{
    public Task<Result<StepSavedResponse>> HandleAsync(string token, SaveTaxAndBankRequest request, CancellationToken ct) =>
        saver.SaveAsync(
            token,
            OnboardingStep.TaxAndBank,
            (candidate, now) => candidate.SaveTaxAndBank(
                request.IrdNumber, request.TaxCode, request.KiwiSaverStatus, request.KiwiSaverRate, request.BankAccount, now),
            ct);
}
