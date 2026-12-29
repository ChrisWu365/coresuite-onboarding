using System.Net;
using System.Text.Json;
using CoreSuite.Modules.Identity.Features.Platform;
using CoreSuite.Modules.Identity.Security;
using CoreSuite.Modules.Identity.Tenants;
using static CoreSuite.IntegrationTests.PlatformKit;

namespace CoreSuite.IntegrationTests;

/// <summary>Status changes and the list (slice 34): only the state machine moves a status, and every change leaves one history row.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
public class PlatformStatusTests(ApiFactory factory)
{
    private static readonly TenantStatus[] All = Enum.GetValues<TenantStatus>();

    // Written by hand from AC-34.11, not read from the machine.
    private static readonly Dictionary<TenantStatus, TenantStatus[]> Allowed = new()
    {
        [TenantStatus.Trial] = [TenantStatus.Active, TenantStatus.Suspended],
        [TenantStatus.Active] = [TenantStatus.PastDue, TenantStatus.Suspended],
        [TenantStatus.PastDue] = [TenantStatus.Active, TenantStatus.Suspended],
        [TenantStatus.Suspended] = [TenantStatus.Active],
        // A leaving company is offered no status change (slice 60).
        [TenantStatus.Leaving] = [],
    };

    public static TheoryData<TenantStatus, TenantStatus> Moves()
    {
        var data = new TheoryData<TenantStatus, TenantStatus>();
        foreach (var from in All)
        {
            foreach (var to in All)
            {
                data.Add(from, to);
            }
        }

        return data;
    }

    /// <summary>A company in the given status, reached through the entity's machine as the code under test would.</summary>
    private async Task<TenantDetail> InAsync(HttpClient admin, TenantStatus status)
    {
        var created = await CreateOkAsync(admin);
        await factory.ChangeTenantAsync(created.Id, tenant =>
        {
            switch (status)
            {
                case TenantStatus.Active: tenant.Activate(); break;
                case TenantStatus.PastDue: tenant.Activate(); tenant.MarkPastDue(); break;
                case TenantStatus.Suspended: tenant.Suspend(); break;
                case TenantStatus.Leaving: tenant.ScheduleDeletion(); break;
            }
        });
        return await GetAsync(admin, created.Id);
    }

    [Theory]
    [Trait("AC", "AC-34.11")]
    [MemberData(nameof(Moves))]
    public async Task Only_the_listed_status_changes_are_offered_and_any_other_is_409(TenantStatus from, TenantStatus to)
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await InAsync(admin, from);
        Assert.Equal(Allowed[from].Order(), tenant.AllowedStatuses.Order());

        using var response = await StatusAsync(admin, tenant.Id, to.ToString(), tenant.Version, reason: to == TenantStatus.Suspended ? "Unpaid invoice" : null);

        if (Allowed[from].Contains(to))
        {
            Assert.Equal(to, (await ReadAsync<TenantDetail>(response)).Status);
        }
        else
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal(from, (await GetAsync(admin, tenant.Id)).Status);
            Assert.Single(await factory.PlatformHistoryAsync(tenant.Id));
        }
    }

    [Fact]
    [Trait("AC", "AC-34.10")]
    [Trait("AC", "AC-34.14")]
    public async Task Reactivating_a_suspended_trial_makes_it_active_and_each_change_writes_one_row_with_its_note()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin, status: "Trial");

        var suspended = await ReadAsync<TenantDetail>(await StatusAsync(admin, tenant.Id, "Suspended", tenant.Version, "Unpaid invoice"));
        var active = await ReadAsync<TenantDetail>(await StatusAsync(admin, tenant.Id, "Active", suspended.Version, "Paid"));

        Assert.Equal((TenantStatus.Suspended, false), (suspended.Status, suspended.HasAccess));
        Assert.Equal((TenantStatus.Active, true), (active.Status, active.HasAccess));
        var history = await factory.PlatformHistoryAsync(tenant.Id);
        Assert.Equal([AuditAction.TenantCreated, AuditAction.TenantSuspended, AuditAction.TenantActivated], history.Select(row => row.Action));
        Assert.Equal([null, "Unpaid invoice", "Paid"], history.Select(row => row.Note));
        Assert.All(history, row => Assert.NotEqual(Guid.Empty, row.UserId));
    }

    [Fact]
    [Trait("AC", "AC-34.10")]
    public async Task A_suspension_needs_a_reason_and_other_changes_take_an_optional_note_of_limited_length()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin, status: "Active");

        using var none = await StatusAsync(admin, tenant.Id, "Suspended", tenant.Version);
        using var blank = await StatusAsync(admin, tenant.Id, "Suspended", tenant.Version, "  ");
        using var tooLong = await StatusAsync(admin, tenant.Id, "PastDue", tenant.Version, new string('x', 501));
        using var withoutNote = await StatusAsync(admin, tenant.Id, "PastDue", tenant.Version);

        Assert.Equal(["reason", "reason", "reason"], [await MembersKit.ErrorFieldAsync(none), await MembersKit.ErrorFieldAsync(blank), await MembersKit.ErrorFieldAsync(tooLong)]);
        Assert.Equal(HttpStatusCode.OK, withoutNote.StatusCode);
        Assert.Equal([AuditAction.TenantCreated, AuditAction.TenantMarkedPastDue], (await factory.PlatformHistoryAsync(tenant.Id)).Select(row => row.Action));
    }

    [Fact]
    [Trait("AC", "AC-34.10")]
    public async Task A_suspension_applies_to_the_next_request_of_a_member_and_reactivation_restores_it()
    {
        var admin = await factory.PlatformAdminAsync();
        var tenant = await CreateOkAsync(admin, status: "Active");
        var owner = await factory.CreateAdminAsync(tenant.Id);
        using var member = await factory.SignInAsync(owner, tenant.Id);
        using (var open = await member.GetAsync("/api/admin/members"))
        {
            Assert.Equal(HttpStatusCode.OK, open.StatusCode);
        }

        var suspended = await ReadAsync<TenantDetail>(await StatusAsync(admin, tenant.Id, "Suspended", tenant.Version, "Unpaid invoice"));
        using (var refused = await member.GetAsync("/api/admin/members"))
        {
            Assert.Equal("tenant_suspended", await ProblemTestKit.ReasonAsync(refused));
        }

        await ReadAsync<TenantDetail>(await StatusAsync(admin, tenant.Id, "Active", suspended.Version));
        using var restored = await member.GetAsync("/api/admin/members");
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-34.9")]
    public async Task The_list_shows_name_status_expiry_created_date_and_active_members_and_nothing_about_employees()
    {
        var admin = await factory.PlatformAdminAsync();
        var first = await CreateOkAsync(admin, status: "Active");
        var second = await CreateOkAsync(admin, status: "Trial");
        await factory.CreateMemberAsync(first.Id, SystemRole.Owner);
        await factory.CreateMemberAsync(first.Id, SystemRole.Member);
        await factory.SuspendAsync(second.Id);

        using var response = await admin.GetAsync(Url);
        var text = await response.Content.ReadAsStringAsync();
        var rows = JsonSerializer.Deserialize<List<TenantListItem>>(text, JsonSerializerOptions.Web)!;

        Assert.Equal(2, rows.Count(row => row.Id == first.Id || row.Id == second.Id));
        Assert.Equal((2, true), (rows.Single(row => row.Id == first.Id).ActiveMembers, rows.Single(row => row.Id == first.Id).HasAccess));
        Assert.Equal((0, false, TenantStatus.Suspended), (rows.Single(row => row.Id == second.Id).ActiveMembers, rows.Single(row => row.Id == second.Id).HasAccess, rows.Single(row => row.Id == second.Id).Status));
        Assert.True(rows.IndexOf(rows.Single(row => row.Id == second.Id)) < rows.IndexOf(rows.Single(row => row.Id == first.Id)), "Newest first.");
        using var document = JsonDocument.Parse(text);
        var names = document.RootElement.EnumerateArray().SelectMany(row => row.EnumerateObject().Select(property => property.Name)).Distinct().Order().ToList();
        Assert.Equal(["activeMembers", "createdAt", "deletionDueAt", "deletionOnHold", "expiresOn", "hasAccess", "id", "name", "status", "version"], names);
    }
}
