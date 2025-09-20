using CSharpFunctionalExtensions;
using BlazorStateMgmtExp.Client.Models;

namespace BlazorStateMgmtExp.Client.Services;

public class AppStateService : IDisposable
{
    private bool _isDisposed;
    private AppState _currentState = AppState.Default;
    private readonly List<Func<AppState, Task>> _stateChangeHandlers = new();

    public AppState CurrentState => _currentState;
    public event Action<AppState>? StateChanged;

    public Result UpdateConnectivity(ConnectivityState newState) =>
        Result.Try(() => _currentState.WithConnectivity(newState), ex => $"Failed to update connectivity: {ex.Message}")
              .Bind(UpdateState);

    public Result UpdateAvailability(AvailabilityState newState) =>
        Result.Try(() => _currentState.WithAvailability(newState), ex => $"Failed to update availability: {ex.Message}")
              .Bind(UpdateState);

    public Result SimulateNetworkError() => UpdateConnectivity(ConnectivityState.Offline);
    public Result SimulateClosedState() => UpdateAvailability(AvailabilityState.Closed);

    public Result SimulateRecovery() =>
        Result.Combine(
            UpdateConnectivity(ConnectivityState.Online),
            UpdateAvailability(AvailabilityState.Open)
        );

    public Result HandleErrorReport(ErrorReport errorReport) =>
        Result.Try(() => DetermineStateChange(errorReport), ex => $"Failed to handle error report: {ex.Message}")
              .Bind(ApplyStateChanges);

    private Result UpdateState(AppState newState) =>
        Result.Try(() =>
        {
            _currentState = newState;
            StateChanged?.Invoke(_currentState);
            NotifyStateChangeHandlers();
        }, ex => $"State update failed: {ex.Message}");

    private Result ApplyStateChanges((ConnectivityState? connectivity, AvailabilityState? availability) changes)
    {
        var results = new List<Result>();

        if (changes.connectivity.HasValue)
            results.Add(UpdateConnectivity(changes.connectivity.Value));

        if (changes.availability.HasValue)
            results.Add(UpdateAvailability(changes.availability.Value));

        return results.Any() ? Result.Combine(results.ToArray()) : Result.Success();
    }

    private async void NotifyStateChangeHandlers()
    {
        if (_isDisposed) return;

        var handlerTasks = _stateChangeHandlers.Select(ExecuteHandlerSafely);
        var results = await Task.WhenAll(handlerTasks);

        var failures = results.Where(r => r.IsFailure).ToList();
        if (failures.Any())
        {
            // In a real app, you'd log these or emit an event for monitoring
            // Could add: public event Action<IReadOnlyList<Result>> HandlerFailures;
            // Then: HandlerFailures?.Invoke(failures);
        }
    }

    private static async Task<Result> ExecuteHandlerSafely(Func<AppState, Task> handler, AppState state)
    {
        try
        {
            await handler(state);
            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure($"Handler failed: {ex.Message}");
        }
    }

    private Task<Result> ExecuteHandlerSafely(Func<AppState, Task> handler) =>
        ExecuteHandlerSafely(handler, _currentState);

    public void RegisterStateChangeHandler(Func<AppState, Task> handler) =>
        _stateChangeHandlers.Add(handler);

    public void RemoveStateChangeHandler(Func<AppState, Task> handler) =>
        _stateChangeHandlers.Remove(handler);

    public void Dispose()
    {
        if (_isDisposed) return;

        _stateChangeHandlers.Clear();
        StateChanged = null;
        _isDisposed = true;
    }

    private static (ConnectivityState? connectivity, AvailabilityState? availability) DetermineStateChange(ErrorReport errorReport) =>
        errorReport.ErrorType switch
        {
            ErrorType.Network => (ConnectivityState.Offline, null),
            ErrorType.Service when errorReport.Severity == ErrorSeverity.Critical => (null, AvailabilityState.Closed),
            ErrorType.API when errorReport.Severity >= ErrorSeverity.High => (null, AvailabilityState.Closed),
            ErrorType.Critical => (ConnectivityState.Offline, AvailabilityState.Closed),
            _ => (null, null)
        };
}