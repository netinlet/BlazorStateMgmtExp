using BlazorStateMgmtExp.Client.Models;

namespace BlazorStateMgmtExp.Client.Services;

public class StateErrorIntegrationService
{
    private readonly AppStateService _stateService;
    private readonly ErrorReportingService _errorReporting;

    public StateErrorIntegrationService(
        AppStateService stateService,
        ErrorReportingService errorReporting)
    {
        _stateService = stateService;
        _errorReporting = errorReporting;

        _errorReporting.RegisterErrorHandler(HandleErrorReport);
    }

    private async Task HandleErrorReport(ErrorReport errorReport)
    {
        var result = _stateService.HandleErrorReport(errorReport);

        if (result.IsFailure)
        {
            await _errorReporting.ReportErrorAsync(new ErrorReport
            {
                Exception = new InvalidOperationException(result.Error),
                ErrorType = ErrorType.Critical,
                Component = "StateErrorIntegration",
                Timestamp = DateTimeOffset.UtcNow,
                Severity = ErrorSeverity.High,
                Context = new Dictionary<string, object>
                {
                    ["OriginalErrorId"] = errorReport.ErrorId,
                    ["OriginalErrorType"] = errorReport.ErrorType.ToString()
                }
            });
        }
    }
}