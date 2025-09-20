namespace BlazorStateMgmtExp.Client.Models;

public enum ErrorType
{
    UI,
    Network,
    API,
    Service,
    Critical
}

public enum ErrorSeverity
{
    Low,
    Medium,
    High,
    Critical
}

public record ErrorReport
{
    public required Exception Exception { get; init; }
    public required ErrorType ErrorType { get; init; }
    public required string Component { get; init; }
    public required DateTimeOffset Timestamp { get; init; }
    public required ErrorSeverity Severity { get; init; }
    public string? UserId { get; init; }
    public string? SessionId { get; init; }
    public Dictionary<string, object> Context { get; init; } = new();
    public string ErrorId { get; init; } = Guid.NewGuid().ToString();
}