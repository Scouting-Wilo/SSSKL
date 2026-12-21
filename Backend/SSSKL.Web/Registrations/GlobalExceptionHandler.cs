using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Domain.Exceptions;
using SSSKL.Web.Logging;

namespace SSSKL.Web.Registrations;

/// <summary>
/// Turns exceptions that escape controllers into RFC 7807 problem responses. Known domain exceptions
/// map to 4xx; anything else is logged and returned as a generic 500 that carries the trace id
/// (never the exception message) so it can be found in Application Insights. A <see cref="ConflictException"/>'s
/// message is written for the user (e.g. "Onvoldoende saldo ...") and is returned as the problem's detail.
/// </summary>
public sealed partial class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    // Non-standard but widely used status for "client closed request"
    private const int StatusClientClosedRequest = 499;

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            LogRequestAborted(logger, httpContext.Request.Method, httpContext.Request.Path);
            httpContext.Response.StatusCode = StatusClientClosedRequest;
            return true;
        }

        var (status, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
            ConflictException => (StatusCodes.Status409Conflict, "Conflict"),
            UnauthorizedAccessException => (StatusCodes.Status403Forbidden, "Forbidden"),
            BadHttpRequestException bad => (bad.StatusCode, "Bad request"),
            ArgumentException => (StatusCodes.Status400BadRequest, "Bad request"),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred")
        };

        if (status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception for {Method} {Path}",
                LogSanitizer.Clean(httpContext.Request.Method), LogSanitizer.Clean(httpContext.Request.Path));
        }
        else
        {
            logger.LogWarning("Request {Method} {Path} failed with {StatusCode}: {ExceptionType}",
                LogSanitizer.Clean(httpContext.Request.Method), LogSanitizer.Clean(httpContext.Request.Path), status,
                exception.GetType().Name);
        }

        httpContext.Response.StatusCode = status;
        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = exception is ConflictException ? exception.Message : null
        };
        problem.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        if (exception is ConflictException { Code: { } code })
        {
            problem.Extensions["code"] = code;
        }

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Request {Method} {Path} was aborted by the client")]
    private static partial void LogRequestAborted(ILogger logger, string method, PathString path);
}
