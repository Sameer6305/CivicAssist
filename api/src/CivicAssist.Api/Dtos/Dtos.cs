using System.ComponentModel.DataAnnotations;
using CivicAssist.Api.Domain;

namespace CivicAssist.Api.Dtos;

// ---------- Auth ----------
public record LoginRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MaxLength(200)] string Password);

public record UserDto(int Id, string Email, string FullName, UserRole Role, int? DepartmentId);

public record LoginResponse(string Token, DateTime ExpiresAt, UserDto User);

// ---------- Service requests ----------
public record CreateRequestDto(
    [Required, StringLength(200, MinimumLength = 5)] string Title,
    [Required, StringLength(4000, MinimumLength = 10)] string Description,
    [Required, StringLength(300, MinimumLength = 3)] string Location);

public record RequestDto(
    int Id,
    string Title,
    string Description,
    string Location,
    RequestStatus Status,
    Priority? Priority,
    TriageStatus TriageStatus,
    int? CategoryId,
    string? CategoryName,
    int? DepartmentId,
    string? DepartmentName,
    int CitizenId,
    string CitizenName,
    int? AssignedToUserId,
    string? AssignedToName,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? ResolvedAt);

public record HistoryDto(
    long Id,
    string Action,
    string? OldValue,
    string? NewValue,
    int? ChangedByUserId,
    string? ChangedByName,
    string? Note,
    DateTime CreatedAt);

public record RequestDetailDto(RequestDto Request, IReadOnlyList<HistoryDto> History, TriageResultDto? Triage);

/// <summary>Latest AI triage run for a request (shown to staff).</summary>
public record TriageResultDto(
    long Id,
    bool Succeeded,
    string? CategoryName,
    Priority? Priority,
    string? DepartmentName,
    string? Reasoning,
    double? Confidence,
    IReadOnlyList<ToolTraceItem> ToolTrace,
    string? Model,
    int? Iterations,
    int DurationMs,
    bool WasOverridden,
    string? OverrideReason,
    string? Error,
    DateTime CreatedAt);

public record UpdateStatusDto(
    [Required] RequestStatus? Status,
    [MaxLength(1000)] string? Note);

public record AssignRequestDto(
    [Required, Range(1, int.MaxValue)] int? AssigneeUserId,
    [MaxLength(1000)] string? Note);

public record ClassificationDto(
    [Required, Range(1, int.MaxValue)] int? CategoryId,
    [Required] Priority? Priority,
    [Required, Range(1, int.MaxValue)] int? DepartmentId,
    [MaxLength(1000)] string? Note);

public class RequestQuery
{
    public RequestStatus? Status { get; init; }
    public int? DepartmentId { get; init; }
    public Priority? Priority { get; init; }
    public int? AssignedToUserId { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}

public record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

// ---------- Lookups ----------
public record DepartmentDto(int Id, string Name);

public record CategoryDto(int Id, string Name, int DefaultDepartmentId);

public record StaffUserDto(int Id, string FullName, string Email, int? DepartmentId, string? DepartmentName);

// ---------- Assistant (RAG) ----------
public record AskRequest(
    [Required, StringLength(1000, MinimumLength = 3)] string Question);

public record CitationDto(int Marker, Guid DocumentId, string Filename, int Page, string Snippet, double Score);

/// <summary>Mode: generative (LLM answer), extractive (no LLM configured), none (not found).</summary>
public record AskResponse(bool Found, string Answer, string Mode, IReadOnlyList<CitationDto> Citations);

public record DocumentDto(Guid DocumentId, string Filename, int Pages, int Chunks, DateTime UploadedAt, bool? Duplicate);

// ---------- Triage agent (contract with the Python service) ----------
public record AgentTriageRequest(int RequestId, string Title, string Description, string Location);

public record ToolTraceItem(string Tool, System.Text.Json.JsonElement Arguments, string Result);

/// <summary>Raw agent output. Priority is a string on purpose: the LLM's answer is validated, not trusted.</summary>
public record AgentTriageResponse(
    int CategoryId,
    string Priority,
    int DepartmentId,
    string Reasoning,
    double Confidence,
    IReadOnlyList<ToolTraceItem> ToolTrace,
    string Model,
    int Iterations);

// Internal lookups for the agent's tools
public record AgentCategoryDto(int Id, string Name, int DefaultDepartmentId, string DefaultDepartmentName);

public record SimilarRequestDto(int Id, string Title, int CategoryId, string CategoryName, Priority? Priority,
    int? DepartmentId, string? DepartmentName);

// ---------- Dashboard ----------
public record CountItem(string Key, int Count);

public record DashboardStatsDto(
    IReadOnlyList<CountItem> ByStatus,
    IReadOnlyList<CountItem> ByDepartment,
    IReadOnlyList<CountItem> ByPriority,
    int Total,
    int UnassignedOpen,
    decimal? AvgResolutionHours);
