namespace Materials.Catalog.Application.Features.Dictionaries;

/// <summary>Osoba; <see cref="PhotoMediaCode"/> to base62 identyfikatora z rejestru mediów (D19).</summary>
public sealed record PersonDto(string Code, string Language, string Name, string? Title, string? Bio, string? PhotoMediaCode);
