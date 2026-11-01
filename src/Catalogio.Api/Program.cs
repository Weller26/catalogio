using Catalogio.Api.Authentication;
using Catalogio.Api.Configuration;
using Catalogio.Api.Controllers;
using Catalogio.Api.Data;
using Catalogio.Api.Observability;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsDevelopment())
{
    DevelopmentEnvironment.AddSettings(builder.Configuration, builder.Environment.ContentRootPath);
}

var internalPort = builder.Configuration.GetValue<int?>("INTERNAL_PORT");
var version = builder.Configuration["APP_VERSION"] ?? "dev";
var revision = builder.Configuration["VCS_REF"] ?? "unknown";

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(ApiConfiguration.ConfigureInputErrors);
builder.Services.AddOpenApi();
builder.Services.AddCatalogioAuthentication(builder.Configuration);
builder.Services.AddDbContext<CatalogioDbContext>(options =>
    options.UseNpgsql(DatabaseConfiguration.GetConnectionString(builder.Configuration, builder.Environment)));
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("postgres", timeout: TimeSpan.FromSeconds(1));
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options => options.IncludeScopes = true);
var logLevel = builder.Configuration["LOG_LEVEL"]?.ToUpperInvariant() switch
{
    "DEBUG" => LogLevel.Debug,
    "INFO" => LogLevel.Information,
    "WARN" => LogLevel.Warning,
    "ERROR" => LogLevel.Error,
    _ => (LogLevel?)null
};
if (logLevel is { } minimum)
{
    builder.Logging.AddFilter("Catalogio.Api", minimum);
}

builder.Services.AddSingleton<CatalogioMetrics>();
builder.Services.AddHostedService<EntityMetricsCollector>();

var app = builder.Build();

if (internalPort is int port)
{
    app.Use(async (context, next) =>
    {
        var path = context.Request.Path.Value?.TrimEnd('/');
        var isInternalEndpoint = string.Equals(path, "/metrics", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(path, "/healthz", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(path, "/readyz", StringComparison.OrdinalIgnoreCase);
        if (isInternalEndpoint != (context.Connection.LocalPort == port))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await next(context);
    });
}

app.UseMiddleware<RequestTelemetry>();
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is BadHttpRequestException badRequest
        ? badRequest.StatusCode
        : StatusCodes.Status500InternalServerError,
    ExceptionHandler = context =>
    {
        var error = context.Response.StatusCode switch
        {
            StatusCodes.Status413PayloadTooLarge => "request body too large",
            >= StatusCodes.Status500InternalServerError => "internal server error",
            _ => "invalid request"
        };

        return context.Response.WriteAsJsonAsync(new ApiError(error), context.RequestAborted);
    }
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapGet("/api/v1/version", () => Results.Json(new { version, revision, pod = Environment.MachineName }));
app.MapGet("/metrics", (CatalogioMetrics metrics) =>
    Results.Text(metrics.Collect(), "text/plain; version=0.0.4; charset=utf-8")).ExcludeFromDescription();
app.MapGet("/healthz", () => Results.Text("ok\n", "text/plain")).ExcludeFromDescription();
app.MapHealthChecks("/readyz", new HealthCheckOptions
{
    ResponseWriter = (context, report) =>
    {
        context.Response.ContentType = "text/plain; charset=utf-8";
        return context.Response.WriteAsync(report.Status == HealthStatus.Healthy ? "ready\n" : "not ready\n",
            context.RequestAborted);
    }
});
app.MapFallbackToFile("/", "login.html").ExcludeFromDescription();
app.MapFallbackToFile("/register", "register.html").ExcludeFromDescription();
app.MapFallbackToFile("/catalog", "catalog.html").ExcludeFromDescription();

app.Run();
