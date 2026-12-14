using System.Net.Http.Json;
using System.Text.Json;

namespace CivicAssist.Api.Tests.Integration;

[Collection(ApiCollection.Name)]
public class GraphQLTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> QueryAsync(HttpClient client, string query, object? variables = null)
    {
        var response = await client.PostAsJsonAsync("/graphql", new { query, variables }, Ct);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static string? ErrorCode(JsonElement result) =>
        result.TryGetProperty("errors", out var errors)
            ? errors[0].GetProperty("extensions").GetProperty("code").GetString()
            : null;

    [Fact]
    public async Task Anonymous_and_citizen_callers_are_rejected()
    {
        factory.SkipIfNoSql();
        const string query = "{ requests(first: 1) { totalCount } }";

        Assert.Equal("AUTH_NOT_AUTHENTICATED", ErrorCode(await QueryAsync(factory.CreateClient(), query)));
        Assert.Equal("AUTH_NOT_AUTHORIZED", ErrorCode(await QueryAsync(await factory.LoginAsync("asha@citizen.local"), query)));
    }

    [Fact]
    public async Task Staff_can_filter_sort_and_page()
    {
        factory.SkipIfNoSql();
        var staff = await factory.LoginAsync("admin@city.local");

        var result = await QueryAsync(staff, """
            query($where: ServiceRequestFilterInput, $order: [ServiceRequestSortInput!]) {
              requests(first: 2, where: $where, order: $order) {
                totalCount
                pageInfo { hasNextPage endCursor }
                nodes { id status title }
              }
            }
            """,
            new { where = new { status = new { eq = "Open" } }, order = new[] { new { title = "ASC" } } });

        var requests = result.GetProperty("data").GetProperty("requests");
        var nodes = requests.GetProperty("nodes").EnumerateArray().ToList();
        Assert.Equal(2, nodes.Count);
        Assert.All(nodes, n => Assert.Equal("Open", n.GetProperty("status").GetString()));
        var titles = nodes.Select(n => n.GetProperty("title").GetString()!).ToList();
        Assert.Equal(titles.Order(StringComparer.OrdinalIgnoreCase), titles);
        Assert.True(requests.GetProperty("totalCount").GetInt32() >= 2);

        // Next page via the cursor: no overlap with page one.
        var cursor = requests.GetProperty("pageInfo").GetProperty("endCursor").GetString();
        var next = await QueryAsync(staff,
            "query($after: String) { requests(first: 2, after: $after, order: [{ title: ASC }], where: { status: { eq: Open } }) { nodes { id } } }",
            new { after = cursor });
        var nextIds = next.GetProperty("data").GetProperty("requests").GetProperty("nodes").EnumerateArray()
            .Select(n => n.GetProperty("id").GetInt32());
        Assert.Empty(nextIds.Intersect(nodes.Select(n => n.GetProperty("id").GetInt32())));
    }

    [Fact]
    public async Task Password_hashes_are_not_part_of_the_schema()
    {
        factory.SkipIfNoSql();
        var staff = await factory.LoginAsync("admin@city.local");

        var result = await QueryAsync(staff, "{ requests(first: 1) { nodes { citizen { passwordHash } } } }");

        Assert.Contains("does not exist", result.GetProperty("errors")[0].GetProperty("message").GetString());
    }

    [Fact]
    public async Task Page_size_is_capped()
    {
        factory.SkipIfNoSql();
        var staff = await factory.LoginAsync("admin@city.local");

        var result = await QueryAsync(staff, "{ requests(first: 500) { totalCount } }");

        Assert.Equal("HC0051", ErrorCode(result));
    }

    [Fact]
    public async Task Dashboard_stats_are_available_over_graphql()
    {
        factory.SkipIfNoSql();
        var staff = await factory.LoginAsync("admin@city.local");

        var result = await QueryAsync(staff, "{ dashboardStats { total byStatus { key count } } }");

        Assert.True(result.GetProperty("data").GetProperty("dashboardStats").GetProperty("total").GetInt32() >= 8);
    }
}
