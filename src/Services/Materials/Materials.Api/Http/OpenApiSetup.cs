using System.ComponentModel.DataAnnotations;
using Materials.Api.Filters;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Materials.Api.Http;

public static class OpenApiSetup
{
    public const string DocumentName = "v1";
    public const string BearerScheme = "Bearer";

    public static IServiceCollection AddMaterialsOpenApi(this IServiceCollection services)
    {
        var requestTypes = RequestBodyTypes();

        return services.AddOpenApi(DocumentName, options =>
        {
            options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_0;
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

                operation.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(BearerScheme, context.Document)] = [] }];
                DescribeRowVersion(operation, context.Description.ActionDescriptor.EndpointMetadata);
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
            if (member?.IsDefined(typeof(RequiredAttribute), inherit: true) == true)
            {
                required.Add(property.Name);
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

    private static bool IsRequiredByContract(OpenApiOperationTransformerContext context, string? name)
        => context.Description.ParameterDescriptions.Any(p =>
            string.Equals(p.Name, name, StringComparison.Ordinal)
            && p.ModelMetadata?.ContainerType is { } container
            && (container == typeof(ReaderParameters) || container == typeof(ExperienceParameter)));
}
