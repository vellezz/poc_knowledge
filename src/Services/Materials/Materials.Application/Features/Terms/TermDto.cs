namespace Materials.Application.Features.Terms;

public sealed record TermDto(string Code, string Language, string Name, string Definition, DateTimeOffset UpdatedAt);
