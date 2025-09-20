using BlazorStateMgmtExp.Client.Models;
using CSharpFunctionalExtensions;

namespace BlazorStateMgmtExp.Client.Services;

public class StateErrorIntegrationService : IDisposable
{
    private bool _isDisposed;
    private readonly AppStateService _stateService;
    private readonly ErrorReportingService _errorReporting;

    public StateErrorIntegrationService(AppStateService stateService, ErrorReportingService errorReporting)
    {
        _stateService = stateService;
        _errorReporting = errorReporting;

        _errorReporting.RegisterErrorHandler(HandleErrorReport);
    }

    private async Task HandleErrorReport(ErrorReport errorReport)
    {
        if (_isDisposed) return;

        await ProcessStateUpdate(errorReport)
                .TapError(async error => await ReportIntegrationError(errorReport, error));
    }

    private Result ProcessStateUpdate(ErrorReport errorReport) =>
        Result.Try(() => _stateService.HandleErrorReport(errorReport))
              .Bind(result => result);

    private async Task ReportIntegrationError(ErrorReport originalError, string error) =>
        await CreateIntegrationErrorReport(originalError, error)
                .Bind(errorReport => _errorReporting.ReportErrorAsync(errorReport));

    private Result<ErrorReport> CreateIntegrationErrorReport(ErrorReport originalError, string error) =>
        Result.Try(() => new ErrorReport
        {
            Exception = new InvalidOperationException(error),
            ErrorType = ErrorType.Critical,
            Component = "StateErrorIntegration",
            Timestamp = DateTimeOffset.UtcNow,
            Severity = ErrorSeverity.High,
            Context = CreateIntegrationContext(originalError)
        }, ex => $"Failed to create integration error report: {ex.Message}");

    private static Dictionary<string, object> CreateIntegrationContext(ErrorReport originalError) =>
        Result.Try(() => new Dictionary<string, object>
        {
            ["OriginalErrorId"] = originalError.ErrorId,
            ["OriginalErrorType"] = originalError.ErrorType.ToString(),
            ["OriginalComponent"] = originalError.Component,
            ["OriginalSeverity"] = originalError.Severity.ToString()
        })
        .Match(
            context => context,
            _ => new Dictionary<string, object>
            {
                ["OriginalErrorId"] = "Unknown",
                ["OriginalErrorType"] = "Unknown"
            }
        );

    public void Dispose()
    {
        if (_isDisposed) return;

        _errorReporting.RemoveErrorHandler(HandleErrorReport);
        _isDisposed = true;
    }
}