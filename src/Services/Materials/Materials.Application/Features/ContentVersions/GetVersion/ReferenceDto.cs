namespace Materials.Application.Features.ContentVersions.GetVersion;

public sealed record ReferenceDto(string Kind, string Code, string Placement, string? Role, bool RequiredForCompletion);
