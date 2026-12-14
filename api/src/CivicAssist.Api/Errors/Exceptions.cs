namespace CivicAssist.Api.Errors;

public abstract class AppException(string message) : Exception(message);

/// <summary>404 - resource does not exist (or the caller may not see it).</summary>
public sealed class NotFoundException(string message) : AppException(message);

/// <summary>409 - request conflicts with the current state of the resource.</summary>
public sealed class ConflictException(string message) : AppException(message);

/// <summary>422 - input is well-formed but breaks a business rule.</summary>
public sealed class BusinessRuleException(string message) : AppException(message);

/// <summary>503 - a downstream dependency (the AI service) is not available.</summary>
public sealed class ServiceUnavailableException(string message, string? upstreamDetail = null) : AppException(message)
{
    /// <summary>What the dependency itself said (logged and stored, not shown to end users).</summary>
    public string? UpstreamDetail { get; } = upstreamDetail;
}
