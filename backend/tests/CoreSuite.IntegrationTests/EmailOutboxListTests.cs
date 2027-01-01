using System.Net;
using CoreSuite.Modules.Hr.Outbox;
using static CoreSuite.IntegrationTests.EmailOutboxAdminKit;

namespace CoreSuite.IntegrationTests;

/// <summary>The admin list of email jobs: filter, order, paging, and what it never shows.</summary>
[Collection(ApiCollections.Compliance), Trait(ApiCollections.Trait, ApiCollections.Compliance)]
[Trait("AC", "AC-05.21")]
public class EmailOutboxListTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Fact]
    public async Task Jobs_are_listed_newest_first_with_the_employee_name_and_never_an_address()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var now = DateTimeOffset.UtcNow;
        var oldest = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Sent, now.AddMinutes(-3));
        var middle = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Failed, now.AddMinutes(-2));
        var newest = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Pending, now.AddMinutes(-1));

        var page = await ListOkAsync(admin);

        Assert.Equal([newest, middle, oldest], page.Items.Select(item => item.Id));
        Assert.Equal((3, 1, 50), (page.TotalCount, page.Page, page.PageSize));
        var failed = page.Items[1];
        Assert.Equal((EmailOutboxKind.HsLink, employee.Id, employee.FullName), (failed.Kind, failed.EmployeeId, failed.RecipientName));
        Assert.Equal((EmailOutboxStatus.Failed, 5, "The email could not be sent. Something unexpected went wrong. Ask your system administrator to check the server log."), (failed.Status, failed.Attempts, failed.LastError));
        Assert.NotNull(page.Items[2].SentAt);
        using var raw = await admin.GetAsync(Url);
        var body = await raw.Content.ReadAsStringAsync();
        Assert.DoesNotContain(employee.Email, body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("@", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_status_filter_narrows_the_list_and_the_total()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var now = DateTimeOffset.UtcNow;
        await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Sent, now.AddMinutes(-3));
        var failed = await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Failed, now.AddMinutes(-2));
        await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Pending, now.AddMinutes(-1));

        var page = await ListOkAsync(admin, "?status=Failed");

        Assert.Equal(failed, Assert.Single(page.Items).Id);
        Assert.Equal(1, page.TotalCount);
    }

    [Fact]
    public async Task Pages_hold_fifty_jobs_and_a_page_past_the_end_is_empty_with_the_real_total()
    {
        using var admin = await AdminAsync();
        await factory.ClearOutboxAsync();
        var employee = await factory.NewLegacyEmployeeAsync(admin);
        var now = DateTimeOffset.UtcNow;
        for (var index = 0; index < 51; index++)
        {
            await factory.AddJobAsync(employee.Id, EmailOutboxStatus.Sent, now.AddSeconds(-index));
        }

        var first = await ListOkAsync(admin, "?page=1");
        var second = await ListOkAsync(admin, "?page=2");
        var past = await ListOkAsync(admin, "?page=3");

        Assert.Equal((50, 51), (first.Items.Count, first.TotalCount));
        Assert.Equal((1, 51, 2), (second.Items.Count, second.TotalCount, second.Page));
        Assert.Empty(past.Items);
        Assert.Equal((51, 3), (past.TotalCount, past.Page));
        Assert.Empty(first.Items.Select(item => item.Id).Intersect(second.Items.Select(item => item.Id)));
    }

    [Theory]
    [InlineData("?status=Bogus")]
    [InlineData("?status=1")]
    [InlineData("?page=0")]
    [InlineData("?page=-1")]
    [InlineData("?page=1000001")]
    [InlineData("?page=abc")]
    public async Task An_invalid_status_or_page_is_a_400(string query)
    {
        using var admin = await AdminAsync();

        using var response = await admin.GetAsync($"{Url}{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Unauthenticated_requests_return_401_and_non_admins_403()
    {
        using var anonymous = factory.CreateClient();
        using var staff = await factory.CreateStaffClientAsync();

        using var unauthenticated = await anonymous.GetAsync(Url);
        using var forbidden = await staff.GetAsync(Url);

        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }
}
