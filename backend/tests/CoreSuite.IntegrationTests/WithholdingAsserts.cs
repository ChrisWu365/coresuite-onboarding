using System.Text.Json;
using System.Text.RegularExpressions;
using CoreSuite.Modules.Hr.Features;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Hr.Features.Employees;

namespace CoreSuite.IntegrationTests;

/// <summary>What a detail may and may not hold for each <see cref="Access"/> (AC-31.11, AC-31.18, AC-31.24).</summary>
internal static class WithholdingAsserts
{
    /// <summary>
    /// The raw text of a response holds none of the recognisable full values, whatever the caller holds (slice 41: they leave the server
    /// only through the show endpoints), and the guarded properties follow the caller's permissions.
    /// </summary>
    public static void AssertNoFullValues(string body, Access access)
    {
        AssertNoGuardedProperties(body, access, "The response");
        foreach (var value in Enum.GetValues<WithheldGroup>().SelectMany(Worker.Withheld))
        {
            Assert.False(HoldsValue(body, value), $"The response holds the value '{value}'.");
        }
    }

    /// <summary>
    /// True when <paramref name="value"/> stands in <paramref name="body"/> as a value of its own: not inside a longer number, and not as
    /// the seconds of a time. A plain substring check failed when a timestamp's seconds matched a pay rate ("06:29:25.508989" holds
    /// "25.50", run 50240097903). A rate is still found as "$25.50", as a JSON number (":25.50,"), with trailing zeros ("25.500") and in history text.
    /// </summary>
    public static bool HoldsValue(string body, string value) =>
        Regex.IsMatch(body, $"(?<![0-9])(?<![0-9]:){Regex.Escape(value)}(?!0*[1-9])", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5));

    /// <summary>The JSON property names each group guards in any admin response, found at any depth (AC-31.11, AC-31.12).</summary>
    private static readonly Dictionary<string, WithheldGroup> GuardedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["dateOfBirthMasked"] = WithheldGroup.Personal,
        ["addressMasked"] = WithheldGroup.Personal,
        ["visaExpiryMasked"] = WithheldGroup.Personal,
        ["visaExpired"] = WithheldGroup.Personal,
        ["visaExpiresSoon"] = WithheldGroup.Personal,
        ["irdNumberMasked"] = WithheldGroup.Personal,
        ["taxCodeProvided"] = WithheldGroup.Personal,
        ["kiwiSaverProvided"] = WithheldGroup.Personal,
        ["bankAccountMasked"] = WithheldGroup.Personal,
        ["ipAddressMasked"] = WithheldGroup.Personal,
        ["healthProvided"] = WithheldGroup.Health,
        ["healthFollowUpCount"] = WithheldGroup.Health,
        ["payRateSet"] = WithheldGroup.Pay,
    };

    /// <summary>The property names of full values: no GET response carries any of them non-null, with any permission (AC-41.1).</summary>
    private static readonly HashSet<string> FullValueNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "dateOfBirth", "address", "visaExpiryDate", "irdNumber", "taxCode", "kiwiSaverStatus", "kiwiSaverRate", "bankAccount",
        "ipAddress", "userAgent", "health", "needsFollowUp", "payRate",
    };

    /// <summary>Every guarded property name: the control of the walk finds each one with full access.</summary>
    public static IReadOnlyCollection<string> AllGuardedNames => GuardedNames.Keys;

    /// <summary>
    /// Walks a JSON body and fails on a non-null property whose name belongs to a group the caller lacks, whatever its value is, so a
    /// withheld value that is not one of the recognisable ones is still caught. With full access the names found are added to
    /// <paramref name="found"/>.
    /// </summary>
    public static void AssertNoGuardedProperties(string body, Access access, string where, ISet<string>? found = null)
    {
        using var document = JsonDocument.Parse(body);
        Walk(document.RootElement, access, where, found);
    }

    private static void Walk(JsonElement element, Access access, string where, ISet<string>? found)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    Walk(item, access, where, found);
                }

                break;
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    // A boolean is never a full value: the log's entries carry the group flags `personal`, `health` and `pay`.
                    Assert.False(property.Value.ValueKind is not (JsonValueKind.Null or JsonValueKind.True or JsonValueKind.False) && FullValueNames.Contains(property.Name), $"{where} holds the full value property '{property.Name}'.");
                    if (property.Value.ValueKind != JsonValueKind.Null && GuardedNames.TryGetValue(property.Name, out var group))
                    {
                        Assert.True(access.Holds(group), $"{where} holds the {group} property '{property.Name}' for {access.Name}.");
                        if (access == Access.Full)
                        {
                            found?.Add(GuardedNames.Keys.Single(name => string.Equals(name, property.Name, StringComparison.OrdinalIgnoreCase)));
                        }
                    }

                    Walk(property.Value, access, where, found);
                }

                break;
        }
    }

    /// <summary>The fields of a candidate detail, group by group; what is always visible is checked in the same call.</summary>
    public static void AssertCandidate(CandidateDetail detail, Access access)
    {
        Assert.Equal(access.Withheld, detail.Withheld);
        AssertGroup(access.Holds(WithheldGroup.Personal), detail.DateOfBirthMasked, detail.AddressMasked, detail.Onboarding.VisaExpiryMasked, detail.Onboarding.VisaExpired,
            detail.Onboarding.IrdNumberMasked, detail.Onboarding.TaxCodeProvided, detail.Onboarding.KiwiSaverProvided, detail.Onboarding.BankAccountMasked);
        AssertGroup(access.Holds(WithheldGroup.Health), detail.Onboarding.HealthProvided, detail.Onboarding.HealthFollowUpCount);
        AssertGroup(access.Holds(WithheldGroup.Pay), detail.PayRateSet);
        // AC-31.24: names, work rights status, phone, emergency contacts and file names stay for everyone who can read the record.
        Assert.NotNull(detail.Onboarding.LegalFirstName);
        Assert.NotNull(detail.Onboarding.LegalLastName);
        Assert.NotNull(detail.Onboarding.WorkRightsStatus);
        Assert.NotNull(detail.Phone);
        Assert.NotNull(detail.EmergencyContactName);
        Assert.NotNull(detail.EmergencyContactPhone);
        Assert.NotNull(detail.EmergencyContactRelationship);
        Assert.NotEmpty(detail.Documents);
    }

    public static void AssertEmployee(EmployeeDetail detail, Access access)
    {
        Assert.Equal(access.Withheld, detail.Withheld);
        var payroll = Assert.IsType<EmployeePayrollResponse>(detail.Payroll);
        AssertGroup(access.Holds(WithheldGroup.Personal), detail.DateOfBirthMasked, detail.AddressMasked, payroll.VisaExpiryMasked, payroll.VisaExpired, payroll.VisaExpiresSoon,
            payroll.IrdNumberMasked, payroll.TaxCodeProvided, payroll.KiwiSaverProvided, payroll.BankAccountMasked);
        Assert.NotNull(payroll.WorkRightsStatus);
        Assert.NotNull(detail.Phone);
        Assert.NotNull(detail.EmergencyContactName);
        Assert.NotEmpty(detail.Documents);
    }

    private static void AssertGroup(bool held, params object?[] values)
    {
        foreach (var value in values)
        {
            if (held)
            {
                Assert.NotNull(value);
            }
            else
            {
                Assert.Null(value);
            }
        }
    }
}
