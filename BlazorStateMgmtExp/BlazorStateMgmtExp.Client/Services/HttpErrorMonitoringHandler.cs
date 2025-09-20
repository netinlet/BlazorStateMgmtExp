using BlazorStateMgmtExp.Client.Models;
using CSharpFunctionalExtensions;
using System.Net;

namespace BlazorStateMgmtExp.Client.Services;

public class HttpErrorMonitoringHandler : DelegatingHandler
{
    private readonly ErrorReportingService _errorReporting;

    public HttpErrorMonitoringHandler(ErrorReportingService errorReporting) =>
        _errorReporting = errorReporting;

    protected override async Task<HttpResponseMessage> SendAsync( HttpRequestMessage request, CancellationToken cancellationToken) =>
        await ExecuteWithErrorHandling(request, () => base.SendAsync(request, cancellationToken))
                .Bind(response => ProcessResponse(request, response))
                .Finally(result => result.Match(
                    response => response,
                    error => throw new Exception(error)
                ));

    private async Task<Result<HttpResponseMessage>> ExecuteWithErrorHandling( HttpRequestMessage request, Func<Task<HttpResponseMessage>> operation) =>
        await Result.Try(operation)
                    .TapError(async error => await ReportGenericError(request, error));

    private async Task<Result<HttpResponseMessage>> ProcessResponse( HttpRequestMessage request, HttpResponseMessage response) =>
        response.IsSuccessStatusCode
            ? Result.Success(response)
            : await ReportHttpError(request, response)
                    .Map(() => response);

    private async Task ReportGenericError(HttpRequestMessage request, string error) =>
        await ReportExceptionError(request, ParseException(error));

    private static Exception ParseException(string error) =>
        error.Contains("HttpRequestException") ? new HttpRequestException(error)
        : error.Contains("TaskCanceledException") ? new TaskCanceledException(error)
        : new Exception(error);

    private async Task<Result> ReportHttpError(HttpRequestMessage request, HttpResponseMessage response) =>
        await ExtractResponseContent(response)
                .Bind(content => CreateHttpErrorReport(request, response, content))
                .Bind(errorReport => _errorReporting.ReportErrorAsync(errorReport));

    private async Task<Result<string>> ExtractResponseContent(HttpResponseMessage response) =>
        await Result.Try(() => response.Content.ReadAsStringAsync(),
                        ex => $"Failed to read response content: {ex.Message}");

    private Result<ErrorReport> CreateHttpErrorReport( HttpRequestMessage request, HttpResponseMessage response, string content) =>
        Result.Try(() =>
        {
            var (errorType, severity) = ClassifyHttpResponse(response.StatusCode);
            return new ErrorReport
            {
                Exception = new HttpRequestException($"HTTP {(int)response.StatusCode} {response.ReasonPhrase}"),
                ErrorType = errorType,
                Component = $"HTTP-{request.Method}",
                Timestamp = DateTimeOffset.UtcNow,
                Severity = severity,
                Context = CreateHttpContext(request, response.StatusCode, content)
            };
        }, ex => $"Failed to create error report: {ex.Message}");

    private async Task<Result> ReportExceptionError(HttpRequestMessage request, Exception ex) =>
        await ClassifyException(ex)
                .Bind(classification => CreateExceptionErrorReport(request, ex, classification))
                .Bind(errorReport => _errorReporting.ReportErrorAsync(errorReport));

    private Result<(ErrorType errorType, string component, ErrorSeverity severity)> ClassifyException(Exception ex) =>
        Result.Success(ex switch
        {
            HttpRequestException => (ErrorType.Network, "HTTP-Network", ErrorSeverity.Critical),
            TaskCanceledException when ex.InnerException is TimeoutException =>
                (ErrorType.Network, "HTTP-Timeout", ErrorSeverity.High),
            _ => (ErrorType.Critical, "HTTP-Unexpected", ErrorSeverity.Critical)
        });

    private Result<ErrorReport> CreateExceptionErrorReport(
        HttpRequestMessage request,
        Exception ex,
        (ErrorType errorType, string component, ErrorSeverity severity) classification) =>
        Result.Try(() => new ErrorReport
        {
            Exception = ex,
            ErrorType = classification.errorType,
            Component = classification.component,
            Timestamp = DateTimeOffset.UtcNow,
            Severity = classification.severity,
            Context = CreateRequestContext(request)
        }, error => $"Failed to create exception error report: {error.Message}");


    private static (ErrorType errorType, ErrorSeverity severity) ClassifyHttpResponse(HttpStatusCode statusCode) =>
        statusCode switch
        {
            HttpStatusCode.ServiceUnavailable => (ErrorType.Service, ErrorSeverity.Critical),
            HttpStatusCode.InternalServerError => (ErrorType.API, ErrorSeverity.High),
            HttpStatusCode.BadGateway => (ErrorType.Network, ErrorSeverity.High),
            HttpStatusCode.GatewayTimeout => (ErrorType.Network, ErrorSeverity.High),
            _ => (ErrorType.API, ErrorSeverity.Medium)
        };

    private static Dictionary<string, object> CreateRequestContext(HttpRequestMessage request) =>
        Result.Try(() => request.RequestUri?.ToString())
              .Map(uri => new Dictionary<string, object>
              {
                  ["RequestUri"] = uri ?? "Unknown",
                  ["RequestMethod"] = request.Method.ToString()
              })
              .Match(
                  context => context,
                  _ => new Dictionary<string, object>
                  {
                      ["RequestUri"] = "Unknown",
                      ["RequestMethod"] = request.Method.ToString()
                  }
              );

    private static Dictionary<string, object> CreateHttpContext( HttpRequestMessage request, HttpStatusCode statusCode, string content) =>
        Result.Try(() => request.RequestUri?.ToString())
              .Map(uri => new Dictionary<string, object>
              {
                  ["RequestUri"] = uri ?? "Unknown",
                  ["StatusCode"] = (int)statusCode,
                  ["ResponseContent"] = content.Length > 1000 ? content[..1000] : content
              })
              .Match(
                  context => context,
                  _ => new Dictionary<string, object>
                  {
                      ["RequestUri"] = "Unknown",
                      ["StatusCode"] = (int)statusCode,
                      ["ResponseContent"] = content.Length > 1000 ? content[..1000] : content
                  }
              );
}