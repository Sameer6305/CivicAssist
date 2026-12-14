using System.Text.Json;
using CivicAssist.Api.Data;
using CivicAssist.Api.Domain;
using CivicAssist.Api.Dtos;
using CivicAssist.Api.Errors;
using CivicAssist.Api.Services.Triage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CivicAssist.Api.Tests.Unit;

public class TriageServiceTests : IDisposable
{
    private readonly CivicDbContext _db;
    private readonly Department _works = new() { Name = "Public Works" };
    private readonly Category _streetlight;
    private readonly ServiceRequest _request;

    public TriageServiceTests()
    {
        _db = new CivicDbContext(new DbContextOptionsBuilder<CivicDbContext>()
            .UseInMemoryDatabase($"triage-{Guid.NewGuid()}").Options);
        _streetlight = new Category { Name = "Streetlight Outage", DefaultDepartment = _works };
        var other = new Category { Name = "Other", DefaultDepartment = _works };
        var citizen = new User { Email = "c@test", FullName = "Citizen", Role = UserRole.Citizen };
        _request = new ServiceRequest
        {
            Title = "Streetlight off", Description = "The light by the bus stop is off.", Location = "MG Road",
            Citizen = citizen, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
        };
        _db.AddRange(_works, _streetlight, other, citizen, _request);
        _db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class FakeAgent(Func<AgentTriageRequest, AgentTriageResponse> respond) : ITriageAgent
    {
        public int Calls { get; private set; }

        public Task<AgentTriageResponse> TriageAsync(AgentTriageRequest request, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(respond(request));
        }
    }

    private AgentTriageResponse Answer(string priority = "Medium", int? category = null, int? department = null) => new(
        category ?? _streetlight.Id, priority, department ?? _works.Id,
        "Single streetlight outage; Public Works handles streetlights.", 0.86,
        [new ToolTraceItem("get_categories", JsonDocument.Parse("{}").RootElement, "[...]")], "test-model", 2);

    private TriageService Service(ITriageAgent agent) => new(_db, agent, NullLogger<TriageService>.Instance);

    [Fact]
    public async Task Applies_a_valid_decision_and_records_the_run()
    {
        var outcome = await Service(new FakeAgent(_ => Answer())).TriageAsync(_request.Id, Ct);

        Assert.Equal(TriageOutcome.Applied, outcome);
        var saved = await _db.ServiceRequests.Include(r => r.History).SingleAsync(r => r.Id == _request.Id, Ct);
        Assert.Equal((_streetlight.Id, Priority.Medium, _works.Id, TriageStatus.Completed),
            (saved.CategoryId, saved.Priority, saved.DepartmentId, saved.TriageStatus));

        // Audit rows are attributed to the agent (no user) with the confidence in the note.
        var aiRows = saved.History.Where(h => h.ChangedByUserId is null).ToList();
        Assert.Equal(["CategoryChanged", "PriorityChanged", "DepartmentChanged"], aiRows.Select(h => h.Action));
        Assert.All(aiRows, h => Assert.StartsWith("AI triage (confidence 86", h.Note));

        var run = await _db.TriageResults.SingleAsync(Ct);
        Assert.True(run.Succeeded);
        Assert.False(run.WasOverridden);
        Assert.Equal(("test-model", 2), (run.Model, run.Iterations));
        Assert.Contains("get_categories", run.ToolTraceJson);
    }

    [Fact]
    public async Task Bad_output_is_corrected_and_the_override_is_recorded()
    {
        _request.Description = "Wire is sparking near the light pole.";
        await _db.SaveChangesAsync(Ct);

        await Service(new FakeAgent(_ => Answer(priority: "Low", department: 999))).TriageAsync(_request.Id, Ct);

        var saved = await _db.ServiceRequests.SingleAsync(r => r.Id == _request.Id, Ct);
        Assert.Equal(Priority.Critical, saved.Priority);
        var run = await _db.TriageResults.SingleAsync(Ct);
        Assert.True(run.WasOverridden);
        Assert.Equal(("Low", 999), (run.SuggestedPriority, run.SuggestedDepartmentId));
        Assert.Contains("Safety rule", run.OverrideReason);
        Assert.Contains("Unknown department", run.OverrideReason);
    }

    [Fact]
    public async Task Agent_failure_marks_the_request_failed_without_guessing()
    {
        var agent = new FakeAgent(_ => throw new ServiceUnavailableException("AI down", "AI service returned 503: LLM is not configured"));

        var outcome = await Service(agent).TriageAsync(_request.Id, Ct);

        Assert.Equal(TriageOutcome.Failed, outcome);
        var saved = await _db.ServiceRequests.Include(r => r.History).SingleAsync(r => r.Id == _request.Id, Ct);
        Assert.Equal(TriageStatus.Failed, saved.TriageStatus);
        Assert.Null(saved.CategoryId);
        Assert.Null(saved.Priority);
        Assert.Contains(saved.History, h => h.Action == "TriageFailed");
        var run = await _db.TriageResults.SingleAsync(Ct);
        Assert.False(run.Succeeded);
        Assert.Equal("AI service returned 503: LLM is not configured", run.Error);
    }

    [Theory]
    [InlineData(TriageStatus.Manual)]
    [InlineData(TriageStatus.Completed)]
    public async Task Requests_not_pending_are_skipped(TriageStatus status)
    {
        _request.TriageStatus = status;
        await _db.SaveChangesAsync(Ct);
        var agent = new FakeAgent(_ => Answer());

        var outcome = await Service(agent).TriageAsync(_request.Id, Ct);

        Assert.Equal(TriageOutcome.Skipped, outcome);
        Assert.Equal(0, agent.Calls);
    }

    [Fact]
    public async Task Missing_request_is_skipped() =>
        Assert.Equal(TriageOutcome.Skipped, await Service(new FakeAgent(_ => Answer())).TriageAsync(12345, Ct));
}
