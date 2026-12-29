using System.Text.Json.Serialization;
using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Candidates;

/// <summary>Why the candidate may work in New Zealand.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<WorkRightsStatus>))]
public enum WorkRightsStatus
{
    NzCitizen,
    AuCitizen,
    NzResident,
    WorkVisa,
    StudentVisa,
}

public static class WorkRights
{
    /// <summary>How long before its expiry a visa is warned about, the expiry date itself included (AC-56.11).</summary>
    public const int ExpiryWarningDays = 90;

    /// <summary>A date further than this from today is a typing error: the wrong year would silence the warning (AC-56.4).</summary>
    private const int PlausibleExpiryYears = 10;


    /// <summary>Only the two visa statuses end on a date; for the others no expiry date is accepted.</summary>
    public static bool RequiresVisaExpiry(WorkRightsStatus status) => status is WorkRightsStatus.WorkVisa or WorkRightsStatus.StudentVisa;

    /// <summary>Whether the visa has expired on <paramref name="day"/>: on the expiry date itself it is still valid.</summary>
    internal static bool VisaExpiredOn(DateOnly? visaExpiryDate, DateOnly day) => visaExpiryDate is { } expiry && expiry < day;

    /// <summary>Not expired, and expiring within <see cref="ExpiryWarningDays"/> days of <paramref name="day"/>.</summary>
    internal static bool VisaExpiresSoonOn(DateOnly? visaExpiryDate, DateOnly day) =>
        visaExpiryDate is { } expiry && !VisaExpiredOn(expiry, day) && expiry <= day.AddDays(ExpiryWarningDays);

    internal static bool IsTooFarAhead(DateOnly expiry, DateOnly today) => expiry > today.AddYears(PlausibleExpiryYears);

    internal static bool IsPlausibleExpiry(DateOnly expiry, DateOnly today) =>
        expiry >= today.AddYears(-PlausibleExpiryYears) && !IsTooFarAhead(expiry, today);

    internal static Error ImplausibleExpiry => OnboardingErrors.Invalid("visaExpiryDate", ImplausibleExpiryMessage);

    internal const string ImplausibleExpiryMessage = "Check the year: the date must be within 10 years of today.";

    /// <summary>Whether the date fits the status: required for a visa, none otherwise. Says nothing about the date itself.</summary>
    internal static Error? CheckPair(WorkRightsStatus status, DateOnly? visaExpiryDate)
    {
        if (!RequiresVisaExpiry(status))
        {
            return visaExpiryDate is null
                ? null
                : OnboardingErrors.Invalid("visaExpiryDate", "A visa expiry date applies only to work and student visas.");
        }

        return visaExpiryDate is null ? OnboardingErrors.Invalid("visaExpiryDate", "Visa expiry date is required.") : null;
    }

    /// <summary>The problem with the status / expiry pair a candidate enters, or null. <paramref name="today"/> is a New Zealand calendar day.</summary>
    internal static Error? CheckExpiry(WorkRightsStatus status, DateOnly? visaExpiryDate, DateOnly today)
    {
        if (CheckPair(status, visaExpiryDate) is { } mismatch)
        {
            return mismatch;
        }

        if (visaExpiryDate is not { } expiry)
        {
            return null;
        }

        if (VisaExpiredOn(expiry, today))
        {
            return OnboardingErrors.Invalid("visaExpiryDate", "Visa expiry date must be today or later.");
        }

        return IsTooFarAhead(expiry, today) ? ImplausibleExpiry : null;
    }
}
