using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Features.Sites;
using CoreSuite.Modules.Hr.Sites;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static CoreSuite.IntegrationTests.SitesApiTests;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class SitesValidationTests(ApiFactory factory)
{
    private const string DuplicateMessage = "A site with this name already exists.";

    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Theory]
    [InlineData("""{ "name": "", "address": "x" }""")]
    [InlineData("""{ "name": "   ", "address": "x" }""")]
    [InlineData("""{ "name": null, "address": "x" }""")]
    [InlineData("""{ "address": "x" }""")]
    public async Task Empty_name_returns_400_on_create_and_update(string body)
    {
        using var client = await AdminAsync();
        var existing = await CreateAsync(client, UniqueName("Keep"), "Original address");

        using var create = await client.PostAsync(SitesUrl, Json(body));
        using var update = await client.PutAsync($"{SitesUrl}/{existing.Id}", Json(body));

        await AssertFieldErrorAsync(create, HttpStatusCode.BadRequest, "name", "Name is required.");
        await AssertFieldErrorAsync(update, HttpStatusCode.BadRequest, "name", "Name is required.");
        var unchanged = await client.GetFromJsonAsync<SiteResponse>($"{SitesUrl}/{existing.Id}");
        Assert.Equal(existing.Name, unchanged!.Name);
        Assert.Equal("Original address", unchanged.Address);
    }

    [Fact]
    public async Task Over_long_fields_return_400_naming_each_field()
    {
        using var client = await AdminAsync();

        using var response = await client.PostAsJsonAsync(SitesUrl, new { name = new string('n', 201), address = new string('a', 501) });

        var errors = await AssertFieldErrorAsync(response, HttpStatusCode.BadRequest, "name", "Name must be at most 200 characters.");
        Assert.Equal("Address must be at most 500 characters.", errors.GetProperty("address")[0].GetString());
    }

    [Fact]
    public async Task Fields_at_their_maximum_length_are_accepted_and_address_is_optional()
    {
        using var client = await AdminAsync();
        var name = UniqueName("Max").PadRight(200, 'n');

        var atLimit = await CreateAsync(client, name, new string('a', 500));
        using var withoutAddress = await client.PostAsync(SitesUrl, Json($$"""{ "name": "{{UniqueName("No address")}}" }"""));

        Assert.Equal(200, atLimit.Name.Length);
        Assert.Equal(500, atLimit.Address.Length);
        Assert.Equal(HttpStatusCode.Created, withoutAddress.StatusCode);
        Assert.Equal(string.Empty, (await withoutAddress.Content.ReadFromJsonAsync<SiteResponse>())!.Address);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "isActive": null }""")]
    [InlineData("""{ "isActive": "yes" }""")]
    public async Task Missing_or_malformed_active_flag_returns_400_and_changes_nothing(string body)
    {
        using var client = await AdminAsync();
        var site = await CreateAsync(client, UniqueName("Flag"));

        using var response = await client.PutAsync($"{SitesUrl}/{site.Id}/active", Json(body));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        var unchanged = await client.GetFromJsonAsync<SiteResponse>($"{SitesUrl}/{site.Id}");
        Assert.True(unchanged!.IsActive);
    }

    [Fact]
    public async Task Unknown_id_returns_404_on_every_route_that_takes_one()
    {
        using var client = await AdminAsync();
        var url = $"{SitesUrl}/{Guid.NewGuid()}";

        using var get = await client.GetAsync(url);
        using var update = await client.PutAsJsonAsync(url, new { name = UniqueName("Ghost"), address = "" });
        using var setActive = await client.PutAsJsonAsync($"{url}/active", new { isActive = false });
        using var notAGuid = await client.GetAsync($"{SitesUrl}/not-a-guid");

        foreach (var response in new[] { get, update, setActive })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(404, problem.GetProperty("status").GetInt32());
            Assert.Equal("Site not found.", problem.GetProperty("detail").GetString());
        }

        Assert.Equal(HttpStatusCode.NotFound, notAGuid.StatusCode);
    }

    [Fact]
    public async Task Duplicate_name_returns_409_on_create_ignoring_case_and_surrounding_spaces()
    {
        using var client = await AdminAsync();
        var name = UniqueName("Warehouse North");
        await CreateAsync(client, name);

        using var sameCase = await client.PostAsJsonAsync(SitesUrl, new { name, address = "" });
        using var otherCase = await client.PostAsJsonAsync(SitesUrl, new { name = name.ToUpperInvariant(), address = "" });
        using var padded = await client.PostAsJsonAsync(SitesUrl, new { name = $"  {name.ToLowerInvariant()} ", address = "" });

        await AssertFieldErrorAsync(sameCase, HttpStatusCode.Conflict, "name", DuplicateMessage);
        await AssertFieldErrorAsync(otherCase, HttpStatusCode.Conflict, "name", DuplicateMessage);
        await AssertFieldErrorAsync(padded, HttpStatusCode.Conflict, "name", DuplicateMessage);
        var all = await client.GetFromJsonAsync<List<SiteResponse>>($"{SitesUrl}?includeInactive=true");
        Assert.Single(all!, site => string.Equals(site.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Duplicate_name_returns_409_on_rename_even_when_the_other_site_is_inactive()
    {
        using var client = await AdminAsync();
        var taken = await CreateAsync(client, UniqueName("Taken"));
        var other = await CreateAsync(client, UniqueName("Other"), "Kept address");
        using var deactivated = await client.PutAsJsonAsync($"{SitesUrl}/{taken.Id}/active", new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, deactivated.StatusCode);

        using var rename = await client.PutAsJsonAsync($"{SitesUrl}/{other.Id}", new { name = taken.Name.ToUpperInvariant(), address = "New address" });

        await AssertFieldErrorAsync(rename, HttpStatusCode.Conflict, "name", DuplicateMessage);
        var unchanged = await client.GetFromJsonAsync<SiteResponse>($"{SitesUrl}/{other.Id}");
        Assert.Equal(other.Name, unchanged!.Name);
        Assert.Equal("Kept address", unchanged.Address);
    }

    [Fact]
    public async Task A_site_can_keep_its_own_name_or_change_only_its_case()
    {
        using var client = await AdminAsync();
        var site = await CreateAsync(client, UniqueName("Own name"));

        using var sameName = await client.PutAsJsonAsync($"{SitesUrl}/{site.Id}", new { name = site.Name, address = "Moved" });
        using var otherCase = await client.PutAsJsonAsync($"{SitesUrl}/{site.Id}", new { name = site.Name.ToUpperInvariant(), address = "Moved" });

        Assert.Equal(HttpStatusCode.OK, sameName.StatusCode);
        Assert.Equal(HttpStatusCode.OK, otherCase.StatusCode);
        var updated = await otherCase.Content.ReadFromJsonAsync<SiteResponse>();
        Assert.Equal(site.Name.ToUpperInvariant(), updated!.Name);
        Assert.Equal("Moved", updated.Address);
    }

    [Fact]
    public async Task Concurrent_creates_of_one_name_yield_exactly_one_site()
    {
        using var client = await AdminAsync();
        var name = UniqueName("Race");

        // Several requests can pass the "is the name taken" check together; the unique index must stop all but one.
        var responses = await Task.WhenAll(Enumerable.Range(0, 12).Select(index =>
            client.PostAsJsonAsync(SitesUrl, new { name = index % 2 == 0 ? name : name.ToUpperInvariant(), address = "" })));

        try
        {
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
            foreach (var response in responses.Where(response => response.StatusCode != HttpStatusCode.Created))
            {
                await AssertFieldErrorAsync(response, HttpStatusCode.Conflict, "name", DuplicateMessage);
            }
        }
        finally
        {
            Array.ForEach(responses, response => response.Dispose());
        }
    }

    [Fact]
    public async Task The_database_itself_rejects_a_name_that_differs_only_by_case()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrDbContext>();
        var name = UniqueName("Index");
        db.Sites.Add(new Site(name, null));
        await db.SaveChangesAsync();

        // Straight through the DbContext, past the handler's own check: only the unique index can refuse this.
        db.Sites.Add(new Site(name.ToUpperInvariant(), null));
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());

        var postgres = Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
        Assert.Equal("ix_sites_name_lower", postgres.ConstraintName);
    }

    private static StringContent Json(string body) => new(body, System.Text.Encoding.UTF8, "application/json");

    /// <summary>Asserts an RFC 7807 validation problem whose <c>errors</c> name the field, and returns <c>errors</c>.</summary>
    private static async Task<JsonElement> AssertFieldErrorAsync(HttpResponseMessage response, HttpStatusCode status, string field, string message)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("title").GetString()));
        var errors = problem.GetProperty("errors");
        Assert.Equal(message, Assert.Single(errors.GetProperty(field).EnumerateArray()).GetString());
        return errors;
    }
}
