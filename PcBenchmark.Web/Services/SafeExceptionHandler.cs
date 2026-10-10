using Microsoft.AspNetCore.Diagnostics;

namespace PcBenchmark.Web.Services;

public sealed class SafeExceptionHandler(ILogger<SafeExceptionHandler> logger) : IExceptionHandler
{
    public ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        logger.LogError(exception, "Unhandled error. Trace: {TraceId}", httpContext.TraceIdentifier);
        return ValueTask.FromResult(false);
    }
}
