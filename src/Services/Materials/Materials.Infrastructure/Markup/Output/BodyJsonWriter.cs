using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Materials.Domain.Markup;
using Materials.Infrastructure.Markup.Model;

namespace Materials.Infrastructure.Markup.Output;

/// <summary>
/// <c>BodyJson</c>: <c>{"schemaVersion":1,"blocks":[…]}</c>, camelCase, bez pól <c>null</c>, bez wcięć,
/// polskie litery bez escapowania. Każdy blok (także w środku bloków specjalnych) dostaje na końcu <c>fallbackText</c>.
/// </summary>
internal static class BodyJsonWriter
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // JSON trafia do bazy i aplikacji, nie do HTML
        WriteIndented = false,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { AddFallbackText } },
    };

    public static string Write(IReadOnlyList<Block> blocks) =>
        JsonSerializer.Serialize(new BodyDocument(MarkupProcessor.SchemaVersion, blocks), Options);

    private static void AddFallbackText(JsonTypeInfo info)
    {
        if (info.Kind != JsonTypeInfoKind.Object || info.Type.IsAbstract || !info.Type.IsAssignableTo(typeof(Block)))
        {
            return;
        }

        var property = info.CreateJsonPropertyInfo(typeof(string), "fallbackText");
        property.Get = block => FallbackText.Of((Block)block);
        property.Order = 1;
        info.Properties.Add(property);
    }

    private sealed record BodyDocument(int SchemaVersion, IReadOnlyList<Block> Blocks);
}
