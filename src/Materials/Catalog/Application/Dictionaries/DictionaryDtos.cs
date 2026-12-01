namespace Materials.Catalog.Application.Dictionaries;

public sealed record TagDto(string Code, string Language, string Name);

public sealed record TagInput(string? Name);

/// <summary>Osoba; <see cref="PhotoMediaCode"/> to base62 identyfikatora z rejestru mediów (D19).</summary>
public sealed record PersonDto(string Code, string Language, string Name, string? Title, string? Bio, string? PhotoMediaCode);

public sealed record PersonInput(string? Name, string? Title, string? Bio, string? PhotoMediaCode);

public sealed record TermDto(string Code, string Language, string Name, string Definition, DateTimeOffset UpdatedAt);

public sealed record TermInput(string? Name, string? Definition);

public sealed record ExperienceDto(string Code, string Name);

public sealed record ExperienceInput(string? Name);

public sealed record LanguageDto(string Code, string Name, string Collation);

public sealed record LanguageInput(string? Name, string? Collation);

/// <summary>Lista słownika bez stronicowania (słowniki experience i języków są krótkie).</summary>
public sealed record ItemList<T>(IReadOnlyList<T> Items);
