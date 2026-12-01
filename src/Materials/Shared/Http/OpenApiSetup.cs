using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Materials.Shared.Http;

/// <summary>
/// Jeden dokument OpenAPI serwisu (<c>v1</c>, OpenAPI 3.0), generowany przy budowaniu do
/// <c>src/Materials/openapi/Materials.json</c>; z niego BFF generuje klienta. Ustala: stabilne <c>operationId</c>
/// (<c>{Kontroler}_{Akcja}</c>), schemat <c>Bearer</c> na każdej operacji z wymaganymi zakresami
/// (<c>x-required-scopes</c>), wymagane parametry <c>experience</c>/<c>language</c> i jednoznaczne nazwy schematów.
/// </summary>
public static class OpenApiSetup
{
    public const string DocumentName = "v1";
    public const string BearerScheme = "Bearer";
    public const string RequiredScopesExtension = "x-required-scopes";

    public static IServiceCollection AddMaterialsOpenApi(this IServiceCollection services)
    {
        var duplicateNames = typeof(OpenApiSetup).Assembly.GetExportedTypes()
            .GroupBy(t => t.Name)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToHashSet(StringComparer.Ordinal);

        return services.AddOpenApi(DocumentName, options =>
        {
            options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_0;
            options.CreateSchemaReferenceId = type => SchemaId(type, duplicateNames);
            // Liczby są w kontrakcie liczbami (serializator przyjmuje też tekst, ale klient ma wysyłać liczby).
            options.AddSchemaTransformer((schema, _, _) =>
            {
                if (schema.Type is { } type && type.HasFlag(JsonSchemaType.String)
                    && (type.HasFlag(JsonSchemaType.Integer) || type.HasFlag(JsonSchemaType.Number)))
                {
                    schema.Type = type & ~JsonSchemaType.String;
                    schema.Pattern = null;
                }

                return Task.CompletedTask;
            });
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "Materials",
                    Version = DocumentName,
                    Description = "API domenowe serwisu materiałów. Woła je wyłącznie BFF z tokenem użytkownika; zasady w docs/contracts/bff-materials.md.",
                };
                document.Servers = [];
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[BearerScheme] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "Token użytkownika z CIAM przekazany przez BFF bez zmian; użytkownik z sub, uprawnienia z zakresów (scope).",
                };
                return Task.CompletedTask;
            });
            options.AddOperationTransformer((operation, context, _) =>
            {
                if (context.Description.ActionDescriptor is ControllerActionDescriptor action)
                {
                    operation.OperationId = $"{action.ControllerName}_{action.ActionName}";
                }

                var scopes = context.Description.ActionDescriptor.EndpointMetadata
                    .OfType<AuthorizeAttribute>()
                    .Select(a => a.Policy)
                    .OfType<string>()
                    .Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal)
                    .ToList();
                operation.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(BearerScheme, context.Document)] = [] }];
                if (scopes.Count > 0)
                {
                    operation.Extensions ??= new Dictionary<string, IOpenApiExtension>();
                    operation.Extensions[RequiredScopesExtension] = new JsonNodeExtension(new JsonArray([.. scopes.Select(s => (JsonNode)s)]));
                    var required = $"Wymagane zakresy: {string.Join(", ", scopes)}.";
                    operation.Description = string.IsNullOrEmpty(operation.Description) ? required : $"{operation.Description}\n\n{required}";
                }

                foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
                {
                    if (parameter.In == ParameterLocation.Query && IsRequiredByContract(context, parameter.Name))
                    {
                        parameter.Required = true;
                        parameter.Description = parameter.Name == "experience"
                            ? "Kod experience ze słownika (stała BFF-a experience); brak albo nieznany — 400 invalid_experience."
                            : "Kod języka ze słownika (ustala BFF); brak albo nieznany — 400 invalid_language.";
                    }
                }

                return Task.CompletedTask;
            });
        });
    }

    /// <summary>Parametry z <c>[Required]</c> w typach parametrów czytelnika (MVC ich nie waliduje, kontrakt — tak).</summary>
    private static bool IsRequiredByContract(OpenApiOperationTransformerContext context, string? name)
        => context.Description.ParameterDescriptions.Any(p =>
            string.Equals(p.Name, name, StringComparison.Ordinal)
            && p.ModelMetadata?.ContainerType is { } container
            && (container == typeof(ReaderParameters) || container == typeof(ExperienceParameter)));

    /// <summary>Domyślna nazwa schematu; typy o tej samej nazwie w różnych przestrzeniach dostają przedrostek z ostatniego członu przestrzeni.</summary>
    private static string? SchemaId(System.Text.Json.Serialization.Metadata.JsonTypeInfo type, HashSet<string> duplicateNames)
    {
        var id = OpenApiOptions.CreateDefaultSchemaReferenceId(type);
        var clr = type.Type;
        return id is not null && duplicateNames.Contains(clr.Name) && clr.Namespace is { } ns
            ? ns[(ns.LastIndexOf('.') + 1)..] + id
            : id;
    }
}
