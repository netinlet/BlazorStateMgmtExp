using CSharpFunctionalExtensions;
using BlazorStateMgmtExp.Client.Models;

namespace BlazorStateMgmtExp.Client.Services;

public class AppStateService
{
    private AppState _currentState = AppState.Default;
    private readonly List<Func<AppState, Task>> _stateChangeHandlers = new();

    public AppState CurrentState => _currentState;
    
    public event Action<AppState>? StateChanged;

    public Result UpdateConnectivity(ConnectivityState newState)
    {
        try
        {
            var newAppState = _currentState.WithConnectivity(newState);
            return UpdateState(newAppState);
        }
        catch (Exception ex)
        {
            return Result.Failure($"Failed to update connectivity: {ex.Message}");
        }
    }

    public Result UpdateAvailability(AvailabilityState newState)
    {
        try
        {
            var newAppState = _currentState.WithAvailability(newState);
            return UpdateState(newAppState);
        }
        catch (Exception ex)
        {
            return Result.Failure($"Failed to update availability: {ex.Message}");
        }
    }

    public Result SimulateNetworkError()
    {
        return UpdateConnectivity(ConnectivityState.Offline);
    }

    public Result SimulateClosedState()
    {
        return UpdateAvailability(AvailabilityState.Closed);
    }

    public Result SimulateRecovery()
    {
        var connectivityResult = UpdateConnectivity(ConnectivityState.Online);
        var availabilityResult = UpdateAvailability(AvailabilityState.Open);
        
        return Result.Combine(connectivityResult, availabilityResult);
    }

    private Result UpdateState(AppState newState)
    {
        try
        {
            _currentState = newState;
            StateChanged?.Invoke(_currentState);
            NotifyStateChangeHandlers();
            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure($"State update failed: {ex.Message}");
        }
    }

    private async void NotifyStateChangeHandlers()
    {
        foreach (var handler in _stateChangeHandlers)
        {
            try
            {
                await handler(_currentState);
            }
            catch
            {
                // Log but don't throw - one handler failure shouldn't break others
            }
        }
    }

    public void RegisterStateChangeHandler(Func<AppState, Task> handler)
    {
        _stateChangeHandlers.Add(handler);
    }

    public Result HandleErrorReport(ErrorReport errorReport)
    {
        try
        {
            var shouldUpdateState = DetermineStateChange(errorReport);

            if (shouldUpdateState.connectivity.HasValue)
            {
                var result = UpdateConnectivity(shouldUpdateState.connectivity.Value);
                if (result.IsFailure) return result;
            }

            if (shouldUpdateState.availability.HasValue)
            {
                var result = UpdateAvailability(shouldUpdateState.availability.Value);
                if (result.IsFailure) return result;
            }

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure($"Failed to handle error report: {ex.Message}");
        }
    }

    private (ConnectivityState? connectivity, AvailabilityState? availability) DetermineStateChange(ErrorReport errorReport)
    {
        return errorReport.ErrorType switch
        {
            ErrorType.Network => (ConnectivityState.Offline, null),
            ErrorType.Service when errorReport.Severity == ErrorSeverity.Critical => (null, AvailabilityState.Closed),
            ErrorType.API when errorReport.Severity >= ErrorSeverity.High => (null, AvailabilityState.Closed),
            ErrorType.Critical => (ConnectivityState.Offline, AvailabilityState.Closed),
            _ => (null, null)
        };
    }
}