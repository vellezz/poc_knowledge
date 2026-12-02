using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace Bff.Common.Hosting;

/// <summary>
/// Publiczny dokument OpenAPI BFF-a (<c>public</c>, OpenAPI 3.0), generowany przy budowaniu do
/// <c>openapi/{Projekt}_public.json</c> (<c>src/Bff/OpenApiDocument.targets</c>): <c>operationId</c> =
/// <c>{Kontroler}_{Akcja}</c>, schemat <c>Bearer</c> na każdej operacji, opisy z końcami linii LF.
/// </summary>
public static class BffOpenApiExtensions
{
    public const string DocumentName = "public";
    public const string BearerScheme = "Bearer";

    public static IServiceCollection AddBffOpenApi(this IServiceCollection services, string title, string description)
        => services.AddOpenApi(DocumentName, options =>
        {
            options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_0;
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo { Title = title, Version = "v1", Description = description };
                document.Servers = [];
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[BearerScheme] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "Token użytkownika z CIAM (odbiorca tego BFF-a i serwisu); BFF przekazuje go serwisowi bez zmian.",
                };
                return Task.CompletedTask;
            });
            options.AddOperationTransformer((operation, context, _) =>
            {
                if (context.Description.ActionDescriptor is ControllerActionDescriptor action)
                    operation.OperationId = $"{action.ControllerName}_{action.ActionName}";
                operation.Summary = Lf(operation.Summary);
                operation.Description = Lf(operation.Description);
                foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
                    parameter.Description = Lf(parameter.Description);
                operation.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(BearerScheme, context.Document)] = [] }];
                return Task.CompletedTask;
            });
            options.AddSchemaTransformer((schema, _, _) =>
            {
                schema.Description = Lf(schema.Description);
                return Task.CompletedTask;
            });
        });

    /// <summary>Opisy z komentarzy XML bez końców linii systemu, na którym zbudowano (ten sam dokument na Windows i Linux).</summary>
    private static string? Lf(string? text) => text?.Replace("\r\n", "\n", StringComparison.Ordinal);
}
