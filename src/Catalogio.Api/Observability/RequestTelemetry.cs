using System.Diagnostics;

namespace Catalogio.Api.Observability;

public sealed class RequestTelemetry(RequestDelegate next, ILogger<RequestTelemetry> logger, CatalogioMetrics metrics)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path;
        if (path.Equals("/metrics", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/healthz", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/readyz", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        var logRequest = path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase);
        var traceId = Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;
        using var scope = logRequest ? logger.BeginScope("TraceId={TraceId}", traceId) : null;
        var startedAt = Stopwatch.GetTimestamp();
        var failed = false;
        try
        {
            await next(context);
        }
        catch
        {
            failed = true;
            throw;
        }
        finally
        {
            var elapsed = Stopwatch.GetElapsedTime(startedAt);
            var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "unmatched";
            var method = context.Request.Method switch
            {
                "GET" or "HEAD" or "POST" or "PUT" or "PATCH" or "DELETE" or "OPTIONS" => context.Request.Method,
                _ => "OTHER"
            };
            var status = context.RequestAborted.IsCancellationRequested ? 499
                : failed ? StatusCodes.Status500InternalServerError : context.Response.StatusCode;
            metrics.RecordRequest(method, route, status, elapsed.TotalSeconds);

            if (logRequest)
            {
                logger.Log(status >= 500 ? LogLevel.Error : LogLevel.Information,
                    "HTTP {Method} {Route} returned {StatusCode} in {ElapsedMs:F2} ms ({TraceId})",
                    method, route, status, elapsed.TotalMilliseconds, traceId);
            }
        }
    }
}
