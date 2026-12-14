using CivicAssist.Api.Data;
using CivicAssist.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace CivicAssist.Api.Services.Triage;

/// <summary>
/// Long-running background service: takes request ids off the queue and triages them one by one.
/// It is a singleton, so it creates a DI scope per item to get a fresh (scoped) DbContext.
/// </summary>
public sealed class TriageWorker(
    ITriageQueue queue,
    IServiceScopeFactory scopes,
    ILogger<TriageWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RequeuePendingAsync(stoppingToken);

        await foreach (var requestId in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var triage = scope.ServiceProvider.GetRequiredService<TriageService>();
                await triage.TriageAsync(requestId, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Never let one bad item stop the worker.
                logger.LogError(ex, "Unexpected error while triaging request {RequestId}", requestId);
            }
        }
    }

    /// <summary>The queue is in memory, so anything still Pending after a restart is queued again.</summary>
    private async Task RequeuePendingAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<CivicDbContext>();
            var pending = await db.ServiceRequests
                .Where(r => r.TriageStatus == TriageStatus.Pending)
                .OrderBy(r => r.Id)
                .Select(r => r.Id)
                .ToListAsync(ct);

            foreach (var id in pending)
                queue.Enqueue(id);

            if (pending.Count > 0)
                logger.LogInformation("Re-queued {Count} pending request(s) for triage", pending.Count);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not re-queue pending requests at startup");
        }
    }
}
