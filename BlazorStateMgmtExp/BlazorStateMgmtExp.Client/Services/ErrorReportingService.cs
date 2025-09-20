using BlazorStateMgmtExp.Client.Models;
using CSharpFunctionalExtensions;

namespace BlazorStateMgmtExp.Client.Services;

public class ErrorReportingService
{
    private readonly List<ErrorReport> _errorHistory = new();
    private readonly List<Func<ErrorReport, Task>> _errorHandlers = new();

    public event Action<ErrorReport>? ErrorReported;

    public async Task<Result> ReportErrorAsync(ErrorReport errorReport)
    {
        try
        {
            _errorHistory.Add(errorReport);

            ErrorReported?.Invoke(errorReport);

            await NotifyErrorHandlers(errorReport);

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure($"Failed to report error: {ex.Message}");
        }
    }

    public IReadOnlyList<ErrorReport> GetErrorHistory() => _errorHistory.AsReadOnly();

    public IReadOnlyList<ErrorReport> GetRecentErrors(TimeSpan timespan)
    {
        var cutoff = DateTimeOffset.UtcNow - timespan;
        return _errorHistory
            .Where(e => e.Timestamp >= cutoff)
            .OrderByDescending(e => e.Timestamp)
            .ToList()
            .AsReadOnly();
    }

    public void RegisterErrorHandler(Func<ErrorReport, Task> handler)
    {
        _errorHandlers.Add(handler);
    }

    public void ClearErrorHistory()
    {
        _errorHistory.Clear();
    }

    private async Task NotifyErrorHandlers(ErrorReport errorReport)
    {
        foreach (var handler in _errorHandlers)
        {
            try
            {
                await handler(errorReport);
            }
            catch
            {
                // Silently handle handler failures to prevent cascading errors
            }
        }
    }
}