using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Materials.Api.Http;

internal static class UnreadableRequest
{
    public const string Code = "bad_request";

    public static IActionResult Problem(ActionContext context)
    {
        var errors = context.ModelState
            .SelectMany(entry => entry.Value!.Errors.Select(error => new ValidationError(CatalogErrorCodes.InvalidValue, Message(error), Field: Field(entry.Key))))
            .ToList();
        var problem = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>().CreateProblemDetails(
            context.HttpContext, StatusCodes.Status400BadRequest, detail: "Żądania nie da się odczytać: brakuje wymaganej wartości albo wartość ma zły format.");
        problem.Extensions["code"] = Code;
        problem.Extensions["errors"] = errors;
        return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
    }

    // The JSON formatter gives no message of its own (its exception text is switched off in Program.cs).
    private static string Message(ModelError error)
    {
        return error.ErrorMessage.Length > 0 ? error.ErrorMessage : "Treści JSON nie da się odczytać: brakuje wymaganego pola albo wartość ma zły typ.";
    }

    // The JSON formatter reports a body member as "$.events[0].type"; the contract names fields without the "$." root.
    private static string? Field(string key)
    {
        var field = key.TrimStart('$').TrimStart('.');
        return field.Length > 0 ? field : null;
    }
}
