namespace Materials.Application.Features.ContentVersions.GetVersion;

public sealed record VersionsFollowUpDto(string Kind, string Code, string? Label, string Role, bool RequiredForCompletion, int Order);
