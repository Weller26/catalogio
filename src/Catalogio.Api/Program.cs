using Catalogio.Api.Authentication;
using Catalogio.Api.Configuration;
using Catalogio.Api.Controllers;
using Catalogio.Api.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsDevelopment())
{
    DevelopmentEnvironment.AddSettings(builder.Configuration, builder.Environment.ContentRootPath);
}

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(ApiConfiguration.ConfigureInputErrors);
builder.Services.AddOpenApi();
builder.Services.AddCatalogioAuthentication(builder.Configuration);
builder.Services.AddDbContext<CatalogioDbContext>(options =>
    options.UseNpgsql(DatabaseConfiguration.GetConnectionString(builder.Configuration, builder.Environment)));

var app = builder.Build();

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
app.MapFallbackToFile("/", "login.html").ExcludeFromDescription();
app.MapFallbackToFile("/register", "register.html").ExcludeFromDescription();
app.MapFallbackToFile("/catalog", "catalog.html").ExcludeFromDescription();

app.Run();
