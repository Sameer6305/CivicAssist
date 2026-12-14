using System.Net;
using System.Net.Http.Json;
using CivicAssist.Api.Domain;
using CivicAssist.Api.Dtos;

namespace CivicAssist.Api.Tests.Integration;

[Collection(ApiCollection.Name)]
public class TriageTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Internal_endpoints_require_the_service_key()
    {
        factory.SkipIfNoSql();
        var client = factory.CreateClient();

        var noKey = await client.GetAsync("/api/internal/categories", Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, noKey.StatusCode);

        // A browser JWT is not enough either.
        var staff = await factory.LoginAsync("admin@city.local");
        Assert.Equal(HttpStatusCode.Unauthorized, (await staff.GetAsync("/api/internal/departments", Ct)).StatusCode);

        client.DefaultRequestHeaders.Add("X-Service-Key", "test");
        var categories = await client.GetFromJsonAsync<List<AgentCategoryDto>>("/api/internal/categories", TestJson.Options, Ct);
        Assert.Contains(categories!, c => c is { Name: "Streetlight Outage", DefaultDepartmentName: "Public Works" });

        var similar = await client.GetFromJsonAsync<List<SimilarRequestDto>>(
            "/api/internal/requests/similar?text=streetlight%20not%20working", TestJson.Options, Ct);
        Assert.Contains(similar!, s => s.CategoryName == "Streetlight Outage");
    }

    [Fact]
    public async Task New_request_is_triaged_in_the_background_and_fails_safely_when_ai_is_down()
    {
        factory.SkipIfNoSql();
        var citizen = await factory.LoginAsync("rahul@citizen.local");
        var created = await citizen.PostAsJsonAsync("/api/requests",
            new CreateRequestDto("Broken water meter", "The water meter outside my house is cracked.", "Baner"), Ct);
        var request = (await created.Content.ReadFromJsonAsync<RequestDto>(TestJson.Options, Ct))!;
        Assert.Equal(TriageStatus.Pending, request.TriageStatus); // API answers before triage runs

        var staff = await factory.LoginAsync("admin@city.local");
        var detail = await factory.WaitForTriageAsync(request.Id);

        Assert.Equal(TriageStatus.Failed, detail.Request.TriageStatus);
        Assert.Null(detail.Request.CategoryId); // nothing guessed
        Assert.Contains(detail.History, h => h.Action == "TriageFailed");
        Assert.NotNull(detail.Triage);
        Assert.False(detail.Triage!.Succeeded);
        Assert.Contains("unreachable", detail.Triage.Error);

        // Citizens never see the agent's internals.
        var citizenView = await citizen.GetFromJsonAsync<RequestDetailDto>($"/api/requests/{request.Id}", TestJson.Options, Ct);
        Assert.Null(citizenView!.Triage);

        // Staff can re-run triage (e.g. after configuring an LLM key).
        var requeue = await staff.PostAsync($"/api/requests/{request.Id}/triage", null, Ct);
        Assert.Equal(HttpStatusCode.Accepted, requeue.StatusCode);
        var again = await factory.WaitForTriageAsync(request.Id);
        Assert.Equal(TriageStatus.Failed, again.Request.TriageStatus);
        Assert.Contains(again.History, h => h.Action == "TriageRequested");
    }
}
