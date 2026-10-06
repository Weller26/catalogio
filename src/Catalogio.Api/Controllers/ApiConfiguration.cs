using Catalogio.Api.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Catalogio.Api.Controllers;

internal static class ApiConfiguration
{
    internal const int RequestBodyLimit = 1024 * 1024;

    internal static void ConfigureInputErrors(ApiBehaviorOptions options)
    {
        var defaultResponse = options.InvalidModelStateResponseFactory;
        options.InvalidModelStateResponseFactory = context =>
        {
            if (context.ActionDescriptor is not ControllerActionDescriptor action)
            {
                return defaultResponse(context);
            }

            var invalidId = context.ModelState.GetFieldValidationState("id") == ModelValidationState.Invalid;
            var controller = action.ControllerTypeInfo.AsType();
            string? error = null;
            if (controller == typeof(AuthController))
            {
                error = action.ActionName == nameof(AuthController.Register)
                    ? "registration failed: invalid JSON"
                    : "invalid JSON";
            }
            else if (controller == typeof(ItemsController))
            {
                error = invalidId ? "invalid item id" : "invalid request body";
            }
            else if (controller == typeof(ItemReferencesController))
            {
                error = action.ActionName switch
                {
                    nameof(ItemReferencesController.DeleteType) when invalidId => "invalid item type id",
                    nameof(ItemReferencesController.DeleteStatus) when invalidId => "invalid item status id",
                    _ => "invalid json"
                };
            }

            return error is null ? defaultResponse(context) : new BadRequestObjectResult(new ApiError(error));
        };
    }
}
