namespace CivicAssist.Api.Domain;

public class Department
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

public class Category
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public int DefaultDepartmentId { get; set; }
    public Department DefaultDepartment { get; set; } = null!;
}

public class User
{
    public int Id { get; set; }
    public required string Email { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public required string FullName { get; set; }
    public UserRole Role { get; set; }
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
}

public class ServiceRequest
{
    public int Id { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public required string Location { get; set; }
    public RequestStatus Status { get; set; } = RequestStatus.Open;
    public Priority? Priority { get; set; }
    public TriageStatus TriageStatus { get; set; } = TriageStatus.Pending;

    public int? CategoryId { get; set; }
    public Category? Category { get; set; }

    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }

    public int CitizenId { get; set; }
    public User Citizen { get; set; } = null!;

    public int? AssignedToUserId { get; set; }
    public User? AssignedTo { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }

    public byte[] RowVersion { get; set; } = [];

    public List<RequestHistory> History { get; set; } = [];

    public List<TriageResult> TriageResults { get; set; } = [];
}

public class RequestHistory
{
    public long Id { get; set; }
    public int RequestId { get; set; }
    public ServiceRequest Request { get; set; } = null!;
    public required string Action { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public int? ChangedByUserId { get; set; }
    public User? ChangedBy { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>One run of the AI triage agent: what it suggested, what was applied, and why.</summary>
public class TriageResult
{
    public long Id { get; set; }
    public int RequestId { get; set; }
    public ServiceRequest Request { get; set; } = null!;

    public bool Succeeded { get; set; }

    // What the agent suggested (raw, before validation)
    public int? SuggestedCategoryId { get; set; }
    public string? SuggestedPriority { get; set; }
    public int? SuggestedDepartmentId { get; set; }

    // What was actually applied after validation / overrides
    public int? CategoryId { get; set; }
    public Category? Category { get; set; }
    public Priority? Priority { get; set; }
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }

    public string? Reasoning { get; set; }
    public double? Confidence { get; set; }
    public string? ToolTraceJson { get; set; }
    public string? Model { get; set; }
    public int? Iterations { get; set; }
    public int DurationMs { get; set; }

    public bool WasOverridden { get; set; }
    public string? OverrideReason { get; set; }
    public string? Error { get; set; }
    public DateTime CreatedAt { get; set; }
}
