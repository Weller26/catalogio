using System.Security.Claims;
using System.Text;
using Catalogio.Api.Controllers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Catalogio.Api.Authentication;

internal static class AuthConfiguration
{
    internal static void AddCatalogioAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var secret = configuration["Authentication:SigningKey"];
        if (string.IsNullOrWhiteSpace(secret))
        {
            secret = configuration["JWT_SECRET"];
        }

        if (string.IsNullOrWhiteSpace(secret) || Encoding.UTF8.GetByteCount(secret) < 32)
        {
            throw new InvalidOperationException("Configure Authentication:SigningKey or JWT_SECRET with at least 32 UTF-8 bytes.");
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        services.AddSingleton(new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<JwtTokens>();
        services.AddScoped<AuthService>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.IncludeErrorDetails = false;
                options.SaveToken = false;
                options.TokenValidationParameters = JwtTokens.ValidationParameters(key);
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = context =>
                    {
                        if (!Guid.TryParse(context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub), out _))
                        {
                            context.Fail("Invalid subject.");
                        }

                        return Task.CompletedTask;
                    },
                    OnChallenge = context =>
                    {
                        context.HandleResponse();
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        context.Response.Headers.WWWAuthenticate = JwtBearerDefaults.AuthenticationScheme;
                        context.Response.Headers.CacheControl = "no-store";

                        const string bearerPrefix = JwtBearerDefaults.AuthenticationScheme + " ";
                        var header = context.Request.Headers.Authorization.ToString();
                        var error = "authorization required";
                        if (header.Length > 0)
                        {
                            var hasToken = header.StartsWith(bearerPrefix, StringComparison.OrdinalIgnoreCase) &&
                                !string.IsNullOrWhiteSpace(header[bearerPrefix.Length..]);
                            error = hasToken ? "unauthorized" : "invalid authorization header";
                        }

                        return context.Response.WriteAsJsonAsync(new ApiError(error), context.HttpContext.RequestAborted);
                    }
                };
            });
        services.AddAuthorization();
    }

    internal static void ConfigureInputErrors(ApiBehaviorOptions options)
    {
        var defaultResponse = options.InvalidModelStateResponseFactory;
        options.InvalidModelStateResponseFactory = context =>
        {
            if (context.ActionDescriptor is ControllerActionDescriptor action &&
                action.ControllerTypeInfo.AsType() == typeof(AuthController))
            {
                var error = action.ActionName == nameof(AuthController.Register)
                    ? "registration failed: invalid JSON"
                    : "invalid JSON";

                return new BadRequestObjectResult(new ApiError(error));
            }

            return defaultResponse(context);
        };
    }
}
