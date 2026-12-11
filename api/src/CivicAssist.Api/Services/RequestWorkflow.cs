using CivicAssist.Api.Domain;

namespace CivicAssist.Api.Services;

/// <summary>Allowed status transitions for a service request. 'Assigned' is only reachable via the assign endpoint.</summary>
public static class RequestWorkflow
{
    private static readonly Dictionary<RequestStatus, RequestStatus[]> Allowed = new()
    {
        [RequestStatus.Open] = [RequestStatus.InProgress, RequestStatus.Resolved, RequestStatus.Closed],
        [RequestStatus.Assigned] = [RequestStatus.InProgress, RequestStatus.Resolved, RequestStatus.Closed],
        [RequestStatus.InProgress] = [RequestStatus.Resolved, RequestStatus.Closed],
        [RequestStatus.Resolved] = [RequestStatus.InProgress, RequestStatus.Closed],
        [RequestStatus.Closed] = []
    };

    public static bool CanTransition(RequestStatus from, RequestStatus to) =>
        Allowed.TryGetValue(from, out var targets) && targets.Contains(to);
}
