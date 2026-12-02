using System.Text.Json.Serialization;

namespace Materials.Api.Http;

/// <summary>Pozycja listy <c>errors</c> w problemie 422: kod, linia treści albo pole komendy, opis.</summary>
public sealed record ApiError(
    string Code,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Line,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Field,
    string Message);
