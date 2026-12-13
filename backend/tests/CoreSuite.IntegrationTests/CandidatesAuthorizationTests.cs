using System.Net;
using System.Net.Http.Json;
using CoreSuite.Modules.Hr;
using CoreSuite.Modules.Hr.Candidates;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static CoreSuite.IntegrationTests.CandidatesApiTests;

namespace CoreSuite.IntegrationTests;

[Collection(ApiCollections.Onboarding), Trait(ApiCollections.Trait, ApiCollections.Onboarding)]
public class CandidatesAuthorizationTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    private static object NewCandidate(string email) => new { fullName = "Jane Doe", email, positionTitle = "Site Manager", payRate = 25.5m, startDate = CandidatesApiTests.FutureStartDate, sendEmail = true };

    private async Task<bool> ExistsAsync(string fullName)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<HrDbContext>().Candidates.AnyAsync(candidate => candidate.FullName == fullName);
    }

    [Fact]
    public async Task Unauthenticated_requests_return_401()
    {
        using var admin = await AdminAsync();
        var existing = await CreateAsync(admin);
        using var client = factory.CreateClient();
        var email = UniqueEmail();

        using var list = await client.GetAsync(CandidatesUrl);
        using var get = await client.GetAsync($"{CandidatesUrl}/{existing.Candidate.Id}");
        using var create = await client.PostAsJsonAsync(CandidatesUrl, NewCandidate(email));
        using var link = await client.PostAsJsonAsync($"{CandidatesUrl}/{existing.Candidate.Id}/link", new { sendEmail = true });

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, get.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, link.StatusCode);
        Assert.DoesNotContain(factory.EmailSender.Sent, message => message.To == email || message.To == existing.Candidate.Email);
    }

    [Fact]
    public async Task Token_for_user_without_admin_role_returns_403_and_changes_nothing()
    {
        using var admin = await AdminAsync();
        var existing = await CreateAsync(admin);
        var staffEmail = $"staff-{Guid.NewGuid():N}@coresuite.test";
        var password = $"Aa1!{Guid.NewGuid():N}";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser<Guid>>>();
            var created = await users.CreateAsync(new IdentityUser<Guid> { UserName = staffEmail, Email = staffEmail }, password);
            Assert.True(created.Succeeded);
        }

        using var client = await factory.CreateApiClientAsync(staffEmail, password);
        var fullName = $"Forbidden {Guid.NewGuid():N}";

        using var list = await client.GetAsync(CandidatesUrl);
        using var get = await client.GetAsync($"{CandidatesUrl}/{existing.Candidate.Id}");
        using var create = await client.PostAsJsonAsync(
            CandidatesUrl, new { fullName, email = UniqueEmail(), positionTitle = "Site Manager", payRate = 25.5m, startDate = CandidatesApiTests.FutureStartDate, sendEmail = false });
        using var link = await client.PostAsJsonAsync($"{CandidatesUrl}/{existing.Candidate.Id}/link", new { sendEmail = false });

        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, get.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, link.StatusCode);
        Assert.False(await ExistsAsync(fullName));
        // The existing link still works: its hash was not replaced.
        await using var check = factory.Services.CreateAsyncScope();
        var row = await check.ServiceProvider.GetRequiredService<HrDbContext>().Candidates.SingleAsync(c => c.Id == existing.Candidate.Id);
        Assert.Equal(CandidateToken.Hash(TokenOf(existing)), row.TokenHash);
    }
}
