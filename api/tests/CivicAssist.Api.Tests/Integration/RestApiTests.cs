using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CivicAssist.Api.Domain;
using CivicAssist.Api.Dtos;

namespace CivicAssist.Api.Tests.Integration;

[Collection(ApiCollection.Name)]
public class RestApiTests(ApiFactory factory)
{
    private const string Citizen = "asha@citizen.local";
    private const string Staff = "admin@city.local";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> ProblemAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private async Task<RequestDto> CreateRequestAsync(string title = "Integration test pothole")
    {
        var citizen = await factory.LoginAsync(Citizen);
        var response = await citizen.PostAsJsonAsync("/api/requests",
            new CreateRequestDto(title, "Created by an integration test run.", "Test Road"), Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<RequestDto>(TestJson.Options, Ct))!;
        await factory.WaitForTriageAsync(created.Id); // avoid racing the background worker
        return created;
    }

    private async Task<int> StaffIdAsync(HttpClient staff, string email)
    {
        var people = await staff.GetFromJsonAsync<List<StaffUserDto>>("/api/staff", TestJson.Options, Ct);
        return people!.Single(p => p.Email == email).Id;
    }

    [Fact]
    public async Task Wrong_password_returns_401_problem_details()
    {
        factory.SkipIfNoSql();
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new { email = Citizen, password = "wrong" }, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var problem = await ProblemAsync(response);
        Assert.Equal("Invalid email or password", problem.GetProperty("title").GetString());
        Assert.True(problem.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task Endpoints_require_a_token_and_the_right_role()
    {
        factory.SkipIfNoSql();
        var anonymous = await factory.CreateClient().GetAsync("/api/requests", Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var citizen = await factory.LoginAsync(Citizen);
        var forbidden = await citizen.GetAsync("/api/dashboard/stats", Ct);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task Invalid_input_returns_400_with_field_errors_and_trace_id()
    {
        factory.SkipIfNoSql();
        var citizen = await factory.LoginAsync(Citizen);

        var response = await citizen.PostAsJsonAsync("/api/requests", new { title = "x", description = "", location = "" }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ProblemAsync(response);
        var errors = problem.GetProperty("errors");
        Assert.True(errors.TryGetProperty("Title", out _));
        Assert.True(errors.TryGetProperty("Description", out _));
        Assert.True(problem.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task Assign_runs_the_stored_procedure_and_writes_an_audit_row()
    {
        factory.SkipIfNoSql();
        var request = await CreateRequestAsync();
        var staff = await factory.LoginAsync(Staff);
        var assigneeId = await StaffIdAsync(staff, "roads@city.local");

        var response = await staff.PostAsJsonAsync($"/api/requests/{request.Id}/assign",
            new AssignRequestDto(assigneeId, "Road crew"), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var assigned = await response.Content.ReadFromJsonAsync<RequestDto>(TestJson.Options, Ct);
        Assert.Equal((RequestStatus.Assigned, "Neha Roads"), (assigned!.Status, assigned.AssignedToName));

        var detail = await staff.GetFromJsonAsync<RequestDetailDto>($"/api/requests/{request.Id}", TestJson.Options, Ct);
        var audit = detail!.History.Last();
        Assert.Equal(("Assigned", assigneeId.ToString(), "Road crew", "Priya Admin"),
            (audit.Action, audit.NewValue, audit.Note, audit.ChangedByName));
    }

    [Fact]
    public async Task Assign_errors_from_the_procedure_map_to_404_409_and_422()
    {
        factory.SkipIfNoSql();
        var staff = await factory.LoginAsync(Staff);
        var assigneeId = await StaffIdAsync(staff, "works@city.local");

        var missing = await staff.PostAsJsonAsync("/api/requests/999999/assign", new AssignRequestDto(assigneeId, null), Ct);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        var closed = await CreateRequestAsync("Will be closed");
        var close = await staff.PatchAsJsonAsync($"/api/requests/{closed.Id}/status", new UpdateStatusDto(RequestStatus.Closed, null), TestJson.Options, Ct);
        Assert.Equal(HttpStatusCode.OK, close.StatusCode);
        var conflict = await staff.PostAsJsonAsync($"/api/requests/{closed.Id}/assign", new AssignRequestDto(assigneeId, null), Ct);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal("Resolved or closed requests cannot be assigned.", (await ProblemAsync(conflict)).GetProperty("detail").GetString());

        var open = await CreateRequestAsync("Assign to a citizen");
        var citizenAssignee = await staff.PostAsJsonAsync($"/api/requests/{open.Id}/assign",
            new AssignRequestDto(open.CitizenId, null), Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, citizenAssignee.StatusCode);

        // The failed attempts changed nothing: the transaction rolled back.
        var after = await staff.GetFromJsonAsync<RequestDetailDto>($"/api/requests/{open.Id}", TestJson.Options, Ct);
        Assert.Null(after!.Request.AssignedToUserId);
        Assert.DoesNotContain(after.History, h => h.Action == "Assigned");
    }

    [Fact]
    public async Task Dashboard_stats_come_from_the_stored_procedure()
    {
        factory.SkipIfNoSql();
        var staff = await factory.LoginAsync(Staff);

        var stats = await staff.GetFromJsonAsync<DashboardStatsDto>("/api/dashboard/stats", TestJson.Options, Ct);

        Assert.True(stats!.Total >= 8); // 8 seeded requests + whatever other tests created
        Assert.Equal(stats.Total, stats.ByStatus.Sum(s => s.Count));
        Assert.Equal(stats.Total, stats.ByDepartment.Sum(s => s.Count));
        Assert.NotNull(stats.AvgResolutionHours);
    }

    [Fact]
    public async Task Assistant_returns_503_when_the_ai_service_is_down()
    {
        factory.SkipIfNoSql();
        var citizen = await factory.LoginAsync(Citizen);

        var response = await citizen.PostAsJsonAsync("/api/assistant/ask", new AskRequest("When is garbage collected?"), Ct);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Service unavailable", (await ProblemAsync(response)).GetProperty("title").GetString());
    }
}
