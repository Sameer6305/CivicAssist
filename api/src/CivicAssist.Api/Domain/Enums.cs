namespace CivicAssist.Api.Domain;

public enum UserRole
{
    Citizen,
    Staff
}

public enum RequestStatus
{
    Open,
    Assigned,
    InProgress,
    Resolved,
    Closed
}

public enum Priority
{
    Low,
    Medium,
    High,
    Critical
}

public enum TriageStatus
{
    Pending,
    Completed,
    Failed,
    Manual
}
