using System.Text.Json;
using CoreSuite.Modules.Hr.Features;
using CoreSuite.Modules.Hr.Features.Candidates;
using CoreSuite.Modules.Hr.Features.Employees;

namespace CoreSuite.IntegrationTests;

/// <summary>What a detail may and may not hold for each <see cref="Access"/> (AC-31.11, AC-31.18, AC-31.24).</summary>
internal static class WithholdingAsserts
{
    /// <summary>
    /// The raw text of a response holds none of the values of a group the caller lacks. <paramref name="expected"/> names the values that must
    /// be there for a group the caller holds (all of the group's values when null), so a test that forgot to look proves nothing.
    /// </summary>
    public static void AssertOnlyHeldValues(string body, Access access, IReadOnlyCollection<string>? expected = null)
    {
        AssertNoGuardedProperties(body, access, "The response");
        foreach (var group in Enum.GetValues<WithheldGroup>())
        {
            foreach (var value in Worker.Withheld(group))
            {
                if (!access.Holds(group))
                {
                    Assert.DoesNotContain(value, body);
                }
                else if (expected is null || expected.Contains(value))
                {
                    Assert.Contains(value, body);
                }
            }
        }
    }

    /// <summary>The JSON property names each group guards in any admin response, found at any depth (AC-31.11, AC-31.12).</summary>
    private static readonly Dictionary<string, WithheldGroup> GuardedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["dateOfBirth"] = WithheldGroup.Personal,
        ["address"] = WithheldGroup.Personal,
        ["visaExpiryDate"] = WithheldGroup.Personal,
        ["visaExpired"] = WithheldGroup.Personal,
        ["irdNumber"] = WithheldGroup.Personal,
        ["taxCode"] = WithheldGroup.Personal,
        ["kiwiSaverStatus"] = WithheldGroup.Personal,
        ["kiwiSaverRate"] = WithheldGroup.Personal,
        ["bankAccount"] = WithheldGroup.Personal,
        ["ipAddress"] = WithheldGroup.Personal,
        ["health"] = WithheldGroup.Health,
        ["needsFollowUp"] = WithheldGroup.Health,
        ["payRate"] = WithheldGroup.Pay,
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
        AssertGroup(access.Holds(WithheldGroup.Personal), detail.DateOfBirth, detail.Address, detail.Onboarding.VisaExpiryDate, detail.Onboarding.VisaExpired,
            detail.Onboarding.IrdNumber, detail.Onboarding.TaxCode, detail.Onboarding.KiwiSaverStatus, detail.Onboarding.KiwiSaverRate, detail.Onboarding.BankAccount);
        AssertGroup(access.Holds(WithheldGroup.Health), detail.Onboarding.Health);
        AssertGroup(access.Holds(WithheldGroup.Pay), detail.PayRate);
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
        AssertGroup(access.Holds(WithheldGroup.Personal), detail.DateOfBirth, detail.Address, payroll.VisaExpiryDate, payroll.VisaExpired,
            payroll.IrdNumber, payroll.TaxCode, payroll.KiwiSaverStatus, payroll.KiwiSaverRate, payroll.BankAccount);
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
