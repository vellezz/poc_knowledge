namespace Materials.Catalog.Application.Features.Dictionaries;

public sealed record TermDto(string Code, string Language, string Name, string Definition, DateTimeOffset UpdatedAt);
