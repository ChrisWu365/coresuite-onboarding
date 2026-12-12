using System.Net;
using CoreSuite.Modules.Hr.Documents;
using static CoreSuite.IntegrationTests.PortalTestKit;

namespace CoreSuite.IntegrationTests;

// Per-link independence and the per-IP caps (Slice 19).
public partial class PublicRateLimitTests
{
    [Fact]
    [Trait("AC", "AC-19.1")]
    public async Task Two_links_from_one_ip_each_get_their_full_budget()
    {
        using var client = ClientFrom(SmallLimits(), NewIp());
        var first = NewToken();
        var second = NewToken();

        var lookups = new List<HttpStatusCode>();
        foreach (var token in new[] { first, second })
        {
            for (var i = 0; i < Lookups; i++)
            {
                using var response = await client.GetAsync($"{PortalUrl}/{token}");
                lookups.Add(response.StatusCode);
            }
        }

        var uploads = new List<HttpStatusCode>();
        foreach (var token in new[] { first, second })
        {
            for (var i = 0; i < Uploads; i++)
            {
                using var response = await PostUploadAsync(client, token, Pdf(), DocumentTypeIds.Other);
                uploads.Add(response.StatusCode);
            }
        }

        Assert.Equal(Enumerable.Repeat(HttpStatusCode.NotFound, Lookups * 2), lookups);
        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, uploads);
    }

    [Fact]
    [Trait("AC", "AC-19.2")]
    public async Task A_link_at_its_limit_is_refused_from_a_second_ip_while_another_link_on_the_first_ip_still_works()
    {
        var host = SmallLimits();
        using var first = ClientFrom(host, NewIp());
        using var second = ClientFrom(host, NewIp());
        var spent = NewToken();
        for (var i = 0; i < Lookups; i++)
        {
            using var allowed = await first.GetAsync($"{PortalUrl}/{spent}");
            Assert.Equal(HttpStatusCode.NotFound, allowed.StatusCode);
        }

        using var fromSecondIp = await second.GetAsync($"{PortalUrl}/{spent}");
        using var otherLink = await first.GetAsync($"{PortalUrl}/{NewToken()}");

        Assert.Equal(HttpStatusCode.TooManyRequests, fromSecondIp.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherLink.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-19.4")]
    public async Task A_made_up_token_is_counted_per_string()
    {
        using var client = ClientFrom(SmallLimits(), NewIp());
        var guess = NewToken();
        for (var i = 0; i < Lookups; i++)
        {
            using var allowed = await client.GetAsync($"{PortalUrl}/{guess}");
            Assert.Equal(HttpStatusCode.NotFound, allowed.StatusCode);
        }

        using var again = await client.GetAsync($"{PortalUrl}/{guess}");
        using var another = await client.GetAsync($"{PortalUrl}/{NewToken()}");

        Assert.Equal(HttpStatusCode.TooManyRequests, again.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, another.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-02.38")]
    [Trait("AC", "AC-19.4")]
    public async Task The_ip_cap_is_per_client_ip_and_made_up_tokens_count_towards_it()
    {
        var host = SmallLimits();
        using var busy = ClientFrom(host, NewIp());
        using var other = ClientFrom(host, NewIp());
        for (var i = 0; i < IpLookups; i++)
        {
            using var allowed = await busy.GetAsync($"{PortalUrl}/{NewToken()}");
            Assert.Equal(HttpStatusCode.NotFound, allowed.StatusCode);
        }

        using var blocked = await busy.GetAsync($"{PortalUrl}/{NewToken()}");
        using var free = await other.GetAsync($"{PortalUrl}/{NewToken()}");

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, free.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-19.4")]
    public async Task The_ip_caps_are_per_policy_so_reaching_the_upload_cap_does_not_block_lookups_or_writes()
    {
        using var client = ClientFrom(SmallLimits(), NewIp());
        for (var i = 0; i < IpUploads; i++)
        {
            using var allowed = await PostUploadAsync(client, NewToken(), Pdf(), DocumentTypeIds.Other);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, allowed.StatusCode);
        }

        using var blocked = await PostUploadAsync(client, NewToken(), Pdf(), DocumentTypeIds.Other);
        using var lookup = await client.GetAsync($"{PortalUrl}/{NewToken()}");
        using var write = await PutStepAsync(client, NewToken(), "health", ValidHealth);

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, lookup.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, write.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-19.4")]
    public async Task The_write_ip_cap_applies_to_step_saves_over_many_links()
    {
        var host = SmallLimits();
        using var busy = ClientFrom(host, NewIp());
        using var other = ClientFrom(host, NewIp());
        for (var i = 0; i < IpWrites; i++)
        {
            using var allowed = await PutStepAsync(busy, NewToken(), "health", ValidHealth);
            Assert.Equal(HttpStatusCode.NotFound, allowed.StatusCode);
        }

        using var blocked = await PutStepAsync(busy, NewToken(), "health", ValidHealth);
        using var free = await PutStepAsync(other, NewToken(), "health", ValidHealth);

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, free.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-19.5")]
    public async Task Requests_refused_by_the_ip_cap_use_no_link_budget_and_a_fresh_link_from_another_ip_gets_its_full_budget()
    {
        var host = SmallLimits();
        using var flooder = ClientFrom(host, NewIp());
        using var neighbour = ClientFrom(host, NewIp());
        for (var i = 0; i < IpLookups; i++)
        {
            using var allowed = await flooder.GetAsync($"{PortalUrl}/{NewToken()}");
            Assert.Equal(HttpStatusCode.NotFound, allowed.StatusCode);
        }

        // As many refused requests as the link budget: if they spent it, the link would be dead for the neighbour.
        var link = NewToken();
        var refused = new List<HttpStatusCode>();
        for (var i = 0; i < Lookups; i++)
        {
            using var response = await flooder.GetAsync($"{PortalUrl}/{link}");
            refused.Add(response.StatusCode);
        }

        var fresh = new List<HttpStatusCode>();
        for (var i = 0; i < Lookups; i++)
        {
            using var response = await neighbour.GetAsync($"{PortalUrl}/{link}");
            fresh.Add(response.StatusCode);
        }

        using var limited = await neighbour.GetAsync($"{PortalUrl}/{link}");

        Assert.Equal(Enumerable.Repeat(HttpStatusCode.TooManyRequests, Lookups), refused);
        Assert.Equal(Enumerable.Repeat(HttpStatusCode.NotFound, Lookups), fresh);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
    }

    [Fact]
    [Trait("AC", "AC-19.4")]
    [Trait("AC", "AC-19.5")]
    public async Task A_request_refused_by_its_link_is_charged_once_to_the_ip_cap()
    {
        const int refusedByLink = 2;
        using var client = ClientFrom(SmallLimits(), NewIp());
        var spent = NewToken();
        for (var i = 0; i < Lookups + refusedByLink; i++)
        {
            using var response = await client.GetAsync($"{PortalUrl}/{spent}");
            Assert.Equal(i < Lookups ? HttpStatusCode.NotFound : HttpStatusCode.TooManyRequests, response.StatusCode);
        }

        // Every request so far reached the server, so it counts once: IpLookups - Lookups - refusedByLink permits are left.
        var fresh = NewToken();
        var passed = 0;
        HttpStatusCode last;
        do
        {
            using var response = await client.GetAsync($"{PortalUrl}/{fresh}");
            last = response.StatusCode;
            passed += last == HttpStatusCode.NotFound ? 1 : 0;
        }
        while (last == HttpStatusCode.NotFound && passed < IpLookups);

        Assert.Equal(IpLookups - Lookups - refusedByLink, passed);
        Assert.Equal(HttpStatusCode.TooManyRequests, last);
    }
}
