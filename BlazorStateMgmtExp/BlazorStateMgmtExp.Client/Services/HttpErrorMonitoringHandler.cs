using BlazorStateMgmtExp.Client.Models;
using System.Net;

namespace BlazorStateMgmtExp.Client.Services;

public class HttpErrorMonitoringHandler : DelegatingHandler
{
    private readonly ErrorReportingService _errorReporting;

    public HttpErrorMonitoringHandler(ErrorReportingService errorReporting)
    {
        _errorReporting = errorReporting;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await base.SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                await ReportHttpError(request, response);
            }

            return response;
        }
        catch (HttpRequestException ex)
        {
            await ReportNetworkError(request, ex);
            throw;
        }
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
        {
            await ReportTimeoutError(request, ex);
            throw;
        }
        catch (Exception ex)
        {
            await ReportUnexpectedError(request, ex);
            throw;
        }
    }

    private async Task ReportHttpError(HttpRequestMessage request, HttpResponseMessage response)
    {
        var errorType = response.StatusCode switch
        {
            HttpStatusCode.ServiceUnavailable => ErrorType.Service,
            HttpStatusCode.InternalServerError => ErrorType.API,
            HttpStatusCode.BadGateway => ErrorType.Network,
            HttpStatusCode.GatewayTimeout => ErrorType.Network,
            _ => ErrorType.API
        };

        var severity = response.StatusCode switch
        {
            HttpStatusCode.ServiceUnavailable => ErrorSeverity.Critical,
            HttpStatusCode.InternalServerError => ErrorSeverity.High,
            HttpStatusCode.BadGateway => ErrorSeverity.High,
            HttpStatusCode.GatewayTimeout => ErrorSeverity.High,
            _ => ErrorSeverity.Medium
        };

        var content = await response.Content.ReadAsStringAsync();
        var exception = new HttpRequestException(
            $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}");

        await _errorReporting.ReportErrorAsync(new ErrorReport
        {
            Exception = exception,
            ErrorType = errorType,
            Component = $"HTTP-{request.Method}",
            Timestamp = DateTimeOffset.UtcNow,
            Severity = severity,
            Context = new Dictionary<string, object>
            {
                ["RequestUri"] = request.RequestUri?.ToString() ?? "Unknown",
                ["StatusCode"] = (int)response.StatusCode,
                ["ResponseContent"] = content.Length > 1000 ? content[..1000] : content
            }
        });
    }

    private async Task ReportNetworkError(HttpRequestMessage request, HttpRequestException ex)
    {
        await _errorReporting.ReportErrorAsync(new ErrorReport
        {
            Exception = ex,
            ErrorType = ErrorType.Network,
            Component = "HTTP-Network",
            Timestamp = DateTimeOffset.UtcNow,
            Severity = ErrorSeverity.Critical,
            Context = new Dictionary<string, object>
            {
                ["RequestUri"] = request.RequestUri?.ToString() ?? "Unknown",
                ["RequestMethod"] = request.Method.ToString()
            }
        });
    }

    private async Task ReportTimeoutError(HttpRequestMessage request, TaskCanceledException ex)
    {
        await _errorReporting.ReportErrorAsync(new ErrorReport
        {
            Exception = ex,
            ErrorType = ErrorType.Network,
            Component = "HTTP-Timeout",
            Timestamp = DateTimeOffset.UtcNow,
            Severity = ErrorSeverity.High,
            Context = new Dictionary<string, object>
            {
                ["RequestUri"] = request.RequestUri?.ToString() ?? "Unknown",
                ["RequestMethod"] = request.Method.ToString()
            }
        });
    }

    private async Task ReportUnexpectedError(HttpRequestMessage request, Exception ex)
    {
        await _errorReporting.ReportErrorAsync(new ErrorReport
        {
            Exception = ex,
            ErrorType = ErrorType.Critical,
            Component = "HTTP-Unexpected",
            Timestamp = DateTimeOffset.UtcNow,
            Severity = ErrorSeverity.Critical,
            Context = new Dictionary<string, object>
            {
                ["RequestUri"] = request.RequestUri?.ToString() ?? "Unknown",
                ["RequestMethod"] = request.Method.ToString()
            }
        });
    }
}