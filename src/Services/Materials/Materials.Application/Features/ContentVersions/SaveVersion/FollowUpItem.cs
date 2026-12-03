namespace Materials.Application.Features.ContentVersions.SaveVersion;

public sealed record FollowUpItem(string Kind, string Code, string? Label, string? Role, bool RequiredForCompletion);
