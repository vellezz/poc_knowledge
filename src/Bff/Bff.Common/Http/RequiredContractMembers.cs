using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace Bff.Common.Http;

/// <summary>
/// Ciało żądania bez pola, które OpenAPI serwisu oznacza jako wymagane, nie wiąże się (400 <c>bad_request</c> BFF-a) —
/// zamiast dostać wartość domyślną typu (np. <c>occurredAt</c> = rok 1) i trafić tak do serwisu. Wymagane pola rozpoznaje
/// po <see cref="RequiredAttribute"/>, który Refitter (NJsonSchema) generuje dla każdego pola z listy <c>required</c>;
/// Refitter 2.4.4 nie potrafi wygenerować <c>[JsonRequired]</c> sam (brak ustawienia, własne szablony są pomijane).
/// </summary>
public static class RequiredContractMembers
{
    public static IMvcBuilder RejectBodiesWithoutRequiredMembers(this IMvcBuilder mvc)
        => mvc.AddJsonOptions(options => options.JsonSerializerOptions.TypeInfoResolver =
            (options.JsonSerializerOptions.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver()).WithAddedModifier(MarkRequired));

    private static void MarkRequired(JsonTypeInfo type)
    {
        foreach (var property in type.Properties)
        {
            if (property.AttributeProvider?.IsDefined(typeof(RequiredAttribute), inherit: true) == true)
                property.IsRequired = true;
        }
    }
}
