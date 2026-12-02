namespace Materials.Application.Features.Terms;

public sealed record DictionariesTermDto(string Code, string Language, string Name, string Definition, DateTimeOffset UpdatedAt);
