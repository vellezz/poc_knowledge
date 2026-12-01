using System.Reflection;
using System.Text.Json;
using Materials.Tests.Integration.Infrastructure;
using Microsoft.Extensions.Options;
using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;
using MvcJsonOptions = Microsoft.AspNetCore.Mvc.JsonOptions;

namespace Materials.Tests.Integration.Http;

/// <summary>
/// Ciała żądań kontrolerów czyta serializator MVC; ma działać jak serializator minimal API (<c>JsonOptions</c> z
/// <c>Microsoft.AspNetCore.Http.Json</c>), którym serwis czytał ciała przed R4 i którym nadal pisze odpowiedzi.
/// </summary>
[Collection("app")]
public class JsonOptionsParityTests(MaterialsAppFixture fixture)
{
    /// <summary>Członkowie, które nie wpływają na kształt JSON (rozwiązywanie metadanych typów, stan tylko do odczytu).</summary>
    private static readonly string[] Ignored =
        [nameof(JsonSerializerOptions.TypeInfoResolver), nameof(JsonSerializerOptions.TypeInfoResolverChain), nameof(JsonSerializerOptions.IsReadOnly)];

    [Fact]
    public void Mvc_body_reading_options_match_the_minimal_api_options_member_by_member()
    {
        var mvc = fixture.Service<IOptions<MvcJsonOptions>>().Value.JsonSerializerOptions;
        var http = fixture.Service<IOptions<HttpJsonOptions>>().Value.SerializerOptions;

        var differences = typeof(JsonSerializerOptions)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0 && !Ignored.Contains(p.Name))
            .Select(p => (p.Name, Mvc: Normalize(p.Name, p.GetValue(mvc)), Http: Normalize(p.Name, p.GetValue(http))))
            .Where(p => !Equals(p.Mvc, p.Http))
            .Select(p => $"{p.Name}: mvc={p.Mvc}, http={p.Http}")
            .ToList();

        differences.Should().BeEmpty();
    }

    /// <summary><c>MaxDepth</c> 0 znaczy domyślne 64; konwertery porównujemy po typach.</summary>
    private static object? Normalize(string name, object? value) => (name, value) switch
    {
        (nameof(JsonSerializerOptions.MaxDepth), 0) => 64,
        (nameof(JsonSerializerOptions.Converters), IEnumerable<System.Text.Json.Serialization.JsonConverter> converters)
            => string.Join(",", converters.Select(c => c.GetType().FullName)),
        _ => value,
    };
}
