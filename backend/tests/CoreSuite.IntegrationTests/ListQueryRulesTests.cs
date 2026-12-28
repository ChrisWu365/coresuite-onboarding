namespace CoreSuite.IntegrationTests;

/// <summary>Slice 52: what both lists refuse.</summary>
[Collection(ApiCollections.Workforce), Trait(ApiCollections.Trait, ApiCollections.Workforce)]
public class ListQueryRulesTests(ApiFactory factory)
{
    private Task<HttpClient> AdminAsync() => factory.CreateApiClientAsync(ApiFactory.AdminEmail, factory.AdminPassword);

    [Theory]
    [Trait("AC", "AC-52.3")]
    [InlineData("employees", "0")]
    [InlineData("employees", "-1")]
    [InlineData("employees", "1000001")]
    [InlineData("employees", "abc")]
    [InlineData("employees", "1.5")]
    [InlineData("candidates", "0")]
    [InlineData("candidates", "1000001")]
    [InlineData("candidates", "abc")]
    public async Task A_page_that_is_not_a_whole_number_from_1_to_a_million_is_400_under_page(string list, string page)
    {
        using var client = await AdminAsync();

        Assert.Equal(["page"], await client.RejectedFieldsAsync($"/api/admin/{list}?page={page}"));
    }

    [Theory]
    [Trait("AC", "AC-52.3")]
    [InlineData("employees")]
    [InlineData("candidates")]
    public async Task The_last_allowed_page_is_accepted_and_empty(string list)
    {
        using var client = await AdminAsync();

        using var response = await client.GetAsync($"/api/admin/{list}?page=1000000");

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"items\":[]", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [Trait("AC", "AC-52.6")]
    [InlineData("employees")]
    [InlineData("candidates")]
    public async Task Search_text_over_254_characters_after_trimming_is_400_under_search(string list)
    {
        using var client = await AdminAsync();

        Assert.Equal(["search"], await client.RejectedFieldsAsync($"/api/admin/{list}?search={new string('a', 255)}"));
        using var padded = await client.GetAsync($"/api/admin/{list}?search=%20%20{new string('a', 254)}%20%20");
        Assert.Equal(System.Net.HttpStatusCode.OK, padded.StatusCode);
    }

    // PostgreSQL text cannot hold a NUL character, so passing one on would be a server error.
    [Theory]
    [Trait("AC", "AC-52.6")]
    [InlineData("employees", "%00")]
    [InlineData("employees", "a%00b")]
    [InlineData("candidates", "%00")]
    [InlineData("candidates", "a%00b")]
    public async Task Search_text_holding_a_nul_character_is_400_under_search(string list, string search)
    {
        using var client = await AdminAsync();

        Assert.Equal(["search"], await client.RejectedFieldsAsync($"/api/admin/{list}?search={search}"));
    }

    [Theory]
    [Trait("AC", "AC-52.8")]
    [InlineData("employees", "Oldest")]
    [InlineData("employees", "1")]
    [InlineData("candidates", "StartDate")]
    [InlineData("candidates", "0")]
    public async Task An_unknown_order_is_400_under_sort(string list, string sort)
    {
        using var client = await AdminAsync();

        Assert.Equal(["sort"], await client.RejectedFieldsAsync($"/api/admin/{list}?sort={sort}"));
    }
}
