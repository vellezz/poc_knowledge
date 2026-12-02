using System.Reflection;
using System.Text.Json.Nodes;
using Materials.Application;
using Materials.Application.BuildingBlocks;
using Materials.Domain;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Materials.Api.Http;

/// <summary>
/// Jeden dokument OpenAPI serwisu (<c>v1</c>, OpenAPI 3.0), generowany przy budowaniu do
/// <c>src/Services/Materials/Materials.Api/openapi/Materials.Api.json</c>; z niego BFF generuje klienta. Ustala: stabilne <c>operationId</c>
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
        // Nazwy publicznych typów serwisu powtarzające się w różnych przestrzeniach (wszystkie warstwy, bez kontraktów zdarzeń).
        Assembly[] service =
            [typeof(MaterialsDomain).Assembly, typeof(MaterialsApplication).Assembly, typeof(DependencyInjection).Assembly, typeof(OpenApiSetup).Assembly];
        var duplicateNames = service.SelectMany(a => a.GetExportedTypes())
            .GroupBy(t => t.Name)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToHashSet(StringComparer.Ordinal);
        var requestTypes = RequestBodyTypes();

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
                ApplyRequired(schema, context.JsonTypeInfo, requestTypes);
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
    /// Lista <c>required</c> mówi prawdę.
    /// <list type="bullet">
    /// <item>Typy ciał żądań (<see cref="RequestBodyTypes"/>): wymagane jest wyłącznie pole z
    /// <see cref="ContractRequiredAttribute"/> (jego brak serwis odrzuca) — wymagane i nienullowalne. Nienullowalność w C#
    /// nic nie znaczy: MVC nie wymaga pól (brak listy to pusta lista, brak flagi to <c>false</c>, o resztę dba walidacja).</item>
    /// <item>Typy odpowiedzi: pole jest wymagane, gdy serwis zawsze je zapisuje — czyli gdy nie jest nullowalne
    /// (odpowiedzi czytelnika i błędy pomijają wartości <c>null</c>).</item>
    /// </list>
    /// </summary>
    private static void ApplyRequired(
        OpenApiSchema schema, System.Text.Json.Serialization.Metadata.JsonTypeInfo typeInfo, HashSet<Type> requestTypes)
    {
        var isRequest = requestTypes.Contains(typeInfo.Type);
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

            if (isRequest)
            {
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
    /// Typy czytane z ciała żądania przez akcje kontrolerów serwisu (parametr z <c>[FromBody]</c> albo złożony bez innego
    /// źródła — tak wiąże je <c>[ApiController]</c>) i wszystkie typy w nich zagnieżdżone (właściwości, elementy list).
    /// </summary>
    internal static HashSet<Type> RequestBodyTypes()
    {
        var result = new HashSet<Type>();
        var actions = typeof(OpenApiSetup).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .SelectMany(t => t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly));
        foreach (var parameter in actions.SelectMany(a => a.GetParameters()))
        {
            var source = parameter.GetCustomAttributes(true).OfType<IBindingSourceMetadata>().FirstOrDefault()?.BindingSource;
            if (source == BindingSource.Body || (source is null && IsComplex(parameter.ParameterType)))
            {
                Collect(parameter.ParameterType, result);
            }
        }

        return result;
    }

    private static bool IsComplex(Type type)
        => !type.IsValueType && type != typeof(string) && type != typeof(CancellationToken);

    private static void Collect(Type type, HashSet<Type> result)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type != typeof(string) && type.GetInterfaces().Append(type).FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>)) is { } enumerable)
        {
            Collect(enumerable.GetGenericArguments()[0], result);
            return;
        }

        if (type.Namespace?.StartsWith("Materials", StringComparison.Ordinal) != true || !result.Add(type))
        {
            return;
        }

        foreach (var property in type.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
        {
            Collect(property.PropertyType, result);
        }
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

    /// <summary>
    /// Domyślna nazwa schematu. Typ o nazwie powtórzonej w serwisie musi mieć jawną nazwę kontraktu
    /// (<see cref="ContractNameAttribute"/>), żeby dokument nie zależał od przestrzeni nazw.
    /// </summary>
    private static string? SchemaId(System.Text.Json.Serialization.Metadata.JsonTypeInfo type, HashSet<string> duplicateNames)
    {
        var id = OpenApiOptions.CreateDefaultSchemaReferenceId(type);
        var clr = type.Type;
        if (id is null || !duplicateNames.Contains(clr.Name)) return id;
        return clr.GetCustomAttribute<ContractNameAttribute>()?.Name
               ?? throw new InvalidOperationException($"Typ {clr.FullName} ma nazwę powtórzoną w serwisie i potrzebuje [ContractName].");
    }
}
