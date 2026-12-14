using System.Diagnostics;
using System.Text.Json;
using CivicAssist.Api.Data;
using CivicAssist.Api.Domain;
using CivicAssist.Api.Dtos;
using CivicAssist.Api.Errors;
using Microsoft.EntityFrameworkCore;

namespace CivicAssist.Api.Services.Triage;

/// <summary>The Python agent, seen from .NET. Implemented by AiServiceClient; faked in tests.</summary>
public interface ITriageAgent
{
    Task<AgentTriageResponse> TriageAsync(AgentTriageRequest request, CancellationToken ct);
}

public enum TriageOutcome { Applied, Failed, Skipped }

/// <summary>Runs the agent for one request, validates its answer and saves the result (or the failure).</summary>
public sealed class TriageService(CivicDbContext db, ITriageAgent agent, ILogger<TriageService> logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<TriageOutcome> TriageAsync(int requestId, CancellationToken ct)
    {
        var request = await db.ServiceRequests.SingleOrDefaultAsync(r => r.Id == requestId, ct);
        if (request is null || request.TriageStatus != TriageStatus.Pending)
            return TriageOutcome.Skipped; // deleted, or staff already classified it

        var stopwatch = Stopwatch.StartNew();
        AgentTriageResponse response;
        try
        {
            response = await agent.TriageAsync(
                new AgentTriageRequest(request.Id, request.Title, request.Description, request.Location), ct);
        }
        catch (Exception ex) when (ex is AppException or HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            var error = ex is ServiceUnavailableException { UpstreamDetail: { } detail } ? detail : ex.Message;
            logger.LogWarning("Triage of request {RequestId} failed: {Error}", requestId, error);
            return await SaveFailureAsync(request, error, (int)stopwatch.ElapsedMilliseconds, ct);
        }

        var categories = await db.Categories.AsNoTracking().ToListAsync(ct);
        var departmentIds = await db.Departments.Select(d => d.Id).ToListAsync(ct);
        var validated = TriageValidator.Validate(
            new TriageSuggestion(response.CategoryId, response.Priority, response.DepartmentId, response.Confidence),
            $"{request.Title} {request.Description}",
            categories,
            departmentIds);

        var now = DateTime.UtcNow;
        var note = $"AI triage (confidence {validated.Confidence:P0})" + (validated.WasOverridden ? ", corrected by rules" : "");
        AddChange(request, "CategoryChanged", request.CategoryId, validated.CategoryId, note, now);
        AddChange(request, "PriorityChanged", request.Priority, validated.Priority, note, now);
        AddChange(request, "DepartmentChanged", request.DepartmentId, validated.DepartmentId, note, now);

        request.CategoryId = validated.CategoryId;
        request.Priority = validated.Priority;
        request.DepartmentId = validated.DepartmentId;
        request.TriageStatus = TriageStatus.Completed;
        request.UpdatedAt = now;

        db.TriageResults.Add(new TriageResult
        {
            RequestId = request.Id,
            Succeeded = true,
            SuggestedCategoryId = response.CategoryId,
            SuggestedPriority = Truncate(response.Priority, 20),
            SuggestedDepartmentId = response.DepartmentId,
            CategoryId = validated.CategoryId,
            Priority = validated.Priority,
            DepartmentId = validated.DepartmentId,
            Reasoning = Truncate(response.Reasoning, 2000),
            Confidence = validated.Confidence,
            ToolTraceJson = JsonSerializer.Serialize(response.ToolTrace, Json),
            Model = Truncate(response.Model, 100),
            Iterations = response.Iterations,
            DurationMs = (int)stopwatch.ElapsedMilliseconds,
            WasOverridden = validated.WasOverridden,
            OverrideReason = validated.WasOverridden ? Truncate(string.Join(" ", validated.Overrides), 1000) : null,
            CreatedAt = now
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Staff changed the request while the agent was thinking: their decision wins.
            logger.LogInformation("Request {RequestId} changed during triage; AI result discarded", requestId);
            return TriageOutcome.Skipped;
        }

        logger.LogInformation("Request {RequestId} triaged: category {Category}, {Priority}, department {Department}{Overridden}",
            requestId, validated.CategoryId, validated.Priority, validated.DepartmentId,
            validated.WasOverridden ? " (overridden)" : "");
        return TriageOutcome.Applied;
    }

    private async Task<TriageOutcome> SaveFailureAsync(ServiceRequest request, string error, int durationMs, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        request.TriageStatus = TriageStatus.Failed;
        request.UpdatedAt = now;
        request.History.Add(new RequestHistory
        {
            Action = "TriageFailed",
            Note = "AI triage was not possible; waiting for manual classification.",
            CreatedAt = now
        });
        db.TriageResults.Add(new TriageResult
        {
            RequestId = request.Id,
            Succeeded = false,
            Error = Truncate(error, 1000),
            DurationMs = durationMs,
            CreatedAt = now
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return TriageOutcome.Skipped;
        }
        return TriageOutcome.Failed;
    }

    private static void AddChange(ServiceRequest request, string action, object? oldValue, object newValue, string note, DateTime now)
    {
        if (Equals(oldValue, newValue)) return;
        request.History.Add(new RequestHistory
        {
            Action = action,
            OldValue = oldValue?.ToString(),
            NewValue = newValue.ToString(),
            ChangedByUserId = null, // null = the AI agent
            Note = note,
            CreatedAt = now
        });
    }

    private static string? Truncate(string? value, int max) =>
        value is null || value.Length <= max ? value : value[..max];
}
