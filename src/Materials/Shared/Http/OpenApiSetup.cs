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
            options.AddSchemaTransformer((schema, context, _) =>
            {
                ApplyRequired(schema, context.JsonTypeInfo);
                schema.Description = Lf(schema.Description);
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
                operation.Summary = Lf(operation.Summary);
                operation.Description = Lf(operation.Description);
                foreach (var response in operation.Responses?.Values.OfType<OpenApiResponse>() ?? [])
                {
                    response.Description = Lf(response.Description);
                }

                if (operation.RequestBody is OpenApiRequestBody body)
                {
                    body.Description = Lf(body.Description);
                }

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

                DescribeRowVersion(operation, context.Description.ActionDescriptor.EndpointMetadata);
                foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
                {
                    parameter.Description = Lf(parameter.Description);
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

    /// <summary>
    /// Lista <c>required</c> mówi prawdę: pole jest wymagane, gdy serwis zawsze je zapisuje (odpowiedzi) albo naprawdę go
    /// żąda (żądania). Pole nullowalne nie jest wymagane — odpowiedzi czytelnika i błędy pomijają wartości <c>null</c>,
    /// a w żądaniach brak to <c>null</c>. Wyjątek: <see cref="ContractRequiredAttribute"/> — wymagane i nienullowalne.
    /// </summary>
    private static void ApplyRequired(OpenApiSchema schema, System.Text.Json.Serialization.Metadata.JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind != System.Text.Json.Serialization.Metadata.JsonTypeInfoKind.Object || schema.Properties is not { Count: > 0 } properties)
        {
            return;
        }

        var nullability = new System.Reflection.NullabilityInfoContext();
        var required = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in typeInfo.Properties)
        {
            if (!properties.TryGetValue(property.Name, out var propertySchema))
            {
                continue;
            }

            var member = property.AttributeProvider as System.Reflection.PropertyInfo;
            if (member?.IsDefined(typeof(ContractRequiredAttribute), inherit: true) == true)
            {
                required.Add(property.Name);
                if (propertySchema is OpenApiSchema inline && inline.Type is { } type)
                {
                    inline.Type = type & ~JsonSchemaType.Null;
                }

                continue;
            }

            var nullable = Nullable.GetUnderlyingType(property.PropertyType) is not null
                           || (member is not null && !property.PropertyType.IsValueType
                               && nullability.Create(member).ReadState == System.Reflection.NullabilityState.Nullable)
                           || (propertySchema is OpenApiSchema { Type: { } t } && t.HasFlag(JsonSchemaType.Null));
            if (!nullable && schema.Required?.Contains(property.Name) == true)
            {
                required.Add(property.Name);
            }
        }

        schema.Required = required;
    }

    /// <summary>
    /// Ochrona przed równoczesną edycją w kontrakcie: zapis z <see cref="RequiresIfMatchAttribute"/> ma wymagany nagłówek
    /// <c>If-Match</c>, a odpowiedzi 2xx akcji z <see cref="RowVersionETagAttribute"/> — nagłówek <c>ETag</c>.
    /// </summary>
    private static void DescribeRowVersion(OpenApiOperation operation, IList<object> metadata)
    {
        if (metadata.OfType<RequiresIfMatchAttribute>().Any())
        {
            operation.Parameters ??= [];
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = "If-Match",
                In = ParameterLocation.Header,
                Required = true,
                Description = "rowVersion wersji (base64, z cudzysłowami ETag albo bez) z ostatniego odczytu lub zapisu; brak — 428 if_match_required, nieczytelny — 400 invalid_if_match, nieaktualny — 409.",
                Schema = new OpenApiSchema { Type = JsonSchemaType.String },
            });
        }

        if (metadata.OfType<RowVersionETagAttribute>().Any())
        {
            foreach (var (status, response) in operation.Responses ?? [])
            {
                if (status.StartsWith('2') && response is OpenApiResponse concrete)
                {
                    concrete.Headers ??= new Dictionary<string, IOpenApiHeader>();
                    concrete.Headers["ETag"] = new OpenApiHeader
                    {
                        Description = "rowVersion wersji (base64 w cudzysłowach) — do nagłówka If-Match przy zapisie.",
                        Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                    };
                }
            }
        }
    }

    /// <summary>Opisy z komentarzy XML bez końców linii systemu, na którym zbudowano (plik CRLF albo LF daje ten sam dokument).</summary>
    private static string? Lf(string? text) => text?.Replace("\r\n", "\n", StringComparison.Ordinal);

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
