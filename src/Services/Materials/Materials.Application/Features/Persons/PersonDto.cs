namespace Materials.Application.Features.Persons;

public sealed record PersonDto(string Code, string Language, string Name, string? Title, string? Bio, string? PhotoMediaCode);
