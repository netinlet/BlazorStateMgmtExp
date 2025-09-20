using BlazorStateMgmtExp.Client.Models;
using CSharpFunctionalExtensions;

namespace BlazorStateMgmtExp.Client.Services;

public class ErrorReportingService : IDisposable
{
    private bool _isDisposed;
    private readonly List<ErrorReport> _errorHistory = new();
    private readonly List<Func<ErrorReport, Task>> _errorHandlers = new();

    public event Action<ErrorReport>? ErrorReported;

    public async Task<Result> ReportErrorAsync(ErrorReport errorReport) =>
        await Result.Try(async () =>
        {
            _errorHistory.Add(errorReport);
            ErrorReported?.Invoke(errorReport);
            await NotifyErrorHandlers(errorReport);
        }, ex => $"Failed to report error: {ex.Message}");

    public IReadOnlyList<ErrorReport> GetErrorHistory() => _errorHistory.AsReadOnly();

    public IReadOnlyList<ErrorReport> GetRecentErrors(TimeSpan timespan) =>
        Result.Try(() => DateTimeOffset.UtcNow - timespan)
              .Map(cutoff => _errorHistory
                  .Where(e => e.Timestamp >= cutoff)
                  .OrderByDescending(e => e.Timestamp)
                  .ToList()
                  .AsReadOnly())
              .Match(
                  success => success,
                  _ => new List<ErrorReport>().AsReadOnly()
              );

    public Result AddErrorHandler(Func<ErrorReport, Task> handler) =>
        Result.Try(() => _errorHandlers.Add(handler),
                   ex => $"Failed to register error handler: {ex.Message}");

    public Result ClearErrorHistory() =>
        Result.Try(() => _errorHistory.Clear(),
                   ex => $"Failed to clear error history: {ex.Message}");

    public void RegisterErrorHandler(Func<ErrorReport, Task> handler) =>
        _errorHandlers.Add(handler);

    public void RemoveErrorHandler(Func<ErrorReport, Task> handler) =>
        _errorHandlers.Remove(handler);

    public void Dispose()
    {
        if (_isDisposed) return;

        _errorHandlers.Clear();
        _errorHistory.Clear();
        ErrorReported = null;
        _isDisposed = true;
    }

    private async Task NotifyErrorHandlers(ErrorReport errorReport)
    {
        if (_isDisposed) return;

        var handlerTasks = _errorHandlers.Select(handler => ExecuteHandlerSafely(handler, errorReport));
        var results = await Task.WhenAll(handlerTasks);

        var failures = results.Where(r => r.IsFailure).ToList();
        if (failures.Any())
        {
            // In a real app, you'd log handler failures or emit monitoring events
            // Could add: public event Action<IReadOnlyList<Result>> HandlerFailures;
            // Then: HandlerFailures?.Invoke(failures);
        }
    }

    private static async Task<Result> ExecuteHandlerSafely(Func<ErrorReport, Task> handler, ErrorReport errorReport)
    {
        try
        {
            await handler(errorReport);
            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure($"Error handler failed: {ex.Message}");
        }
    }
}