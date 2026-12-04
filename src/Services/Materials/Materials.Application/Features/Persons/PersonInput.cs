namespace Materials.Application.Features.Persons;

public sealed record PersonInput(string? Name, string? Title = null, string? Bio = null, string? PhotoMediaCode = null);
