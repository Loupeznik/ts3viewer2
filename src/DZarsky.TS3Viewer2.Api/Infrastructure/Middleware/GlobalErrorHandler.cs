using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace DZarsky.TS3Viewer2.Api.Infrastructure.Middleware;

/// <summary>
/// Logs unhandled exceptions and answers with a generic problem response that never exposes exception details
/// </summary>
public sealed class GlobalErrorHandler : IExceptionHandler
{
    private readonly Serilog.ILogger _logger;
    private readonly IProblemDetailsService _problemDetailsService;

    public GlobalErrorHandler(Serilog.ILogger logger, IProblemDetailsService problemDetailsService)
    {
        _logger = logger;
        _problemDetailsService = problemDetailsService;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is BadHttpRequestException badRequest)
        {
            httpContext.Response.StatusCode = badRequest.StatusCode;
        }
        else
        {
            _logger.Error(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
            httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        }

        return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Title = "An error has occurred",
                Status = httpContext.Response.StatusCode,
                Instance = httpContext.TraceIdentifier
            }
        });
    }
}
