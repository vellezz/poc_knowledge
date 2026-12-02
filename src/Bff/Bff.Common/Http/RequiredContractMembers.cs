using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace Bff.Common.Http;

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
