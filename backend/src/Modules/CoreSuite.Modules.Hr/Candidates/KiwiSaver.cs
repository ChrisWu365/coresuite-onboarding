using System.Text.Json.Serialization;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Candidates;

[JsonConverter(typeof(JsonStringEnumConverter<KiwiSaverStatus>))]
public enum KiwiSaverStatus
{
    Enrolled,
    OptOut,
    SavingsSuspension,
    NotEligible,
}

public static class KiwiSaver
{
    /// <summary>The employee contribution rates in percent (3.5 % is the default rate since 1 April 2026).</summary>
    public static readonly IReadOnlyList<decimal> Rates = [3m, 3.5m, 4m, 6m, 8m, 10m];

    /// <summary>The problem with the status / rate pair, or null: <c>Enrolled</c> needs a listed rate, the others accept none.</summary>
    internal static Error? CheckRate(KiwiSaverStatus status, decimal? rate)
    {
        if (status != KiwiSaverStatus.Enrolled)
        {
            return rate is null ? null : OnboardingErrors.Invalid("kiwiSaverRate", "A contribution rate applies only when enrolled.");
        }

        return rate is { } value && Rates.Contains(value)
            ? null
            : OnboardingErrors.Invalid("kiwiSaverRate", "Choose a contribution rate: 3, 3.5, 4, 6, 8 or 10 %.");
    }
}
