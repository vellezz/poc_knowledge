namespace Materials.Catalog.Application.Features.Reading;

/// <summary>Osoba z podpisu w języku żądania; <see cref="Role"/> to <c>author|reviewer</c>.</summary>
public sealed record PersonDto(string Code, string Name, string? Title, string? Bio, string? PhotoMediaCode, string Role);
