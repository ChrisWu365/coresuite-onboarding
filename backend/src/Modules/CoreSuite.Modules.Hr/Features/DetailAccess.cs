using CoreSuite.SharedKernel;

namespace CoreSuite.Modules.Hr.Features;

/// <summary>
/// Which groups of sensitive details the caller may read (slice 40). Built once from <see cref="ICurrentMember"/> and passed,
/// as a required parameter, to everything that builds a candidate or employee detail, so a new caller cannot forget to withhold.
/// </summary>
public sealed record DetailAccess(bool Personal, bool Health, bool Pay, bool SiteLimited)
{
    public static DetailAccess Of(ICurrentMember member) => new(
        member.Has(PermissionKey.SensitiveDataRead), member.Has(PermissionKey.HealthRead), member.Has(PermissionKey.PayRead), member.SiteLimited);

    /// <summary>All three groups: the candidate's personal link opens all of them, so only such a caller may hold it (AC-31.23).</summary>
    public bool Full => Personal && Health && Pay;

    /// <summary>Every group the caller may not read, in the order <c>Personal</c>, <c>Health</c>, <c>Pay</c>; empty for full access.</summary>
    public IReadOnlyList<WithheldGroup> Withheld()
    {
        var withheld = new List<WithheldGroup>(3);
        if (!Personal)
        {
            withheld.Add(WithheldGroup.Personal);
        }

        if (!Health)
        {
            withheld.Add(WithheldGroup.Health);
        }

        if (!Pay)
        {
            withheld.Add(WithheldGroup.Pay);
        }

        if (SiteLimited)
        {
            withheld.Add(WithheldGroup.Records);
        }

        return withheld;
    }
}
