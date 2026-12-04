namespace Materials.Domain.ContentVersions;

public sealed record FollowUpInput(string? Kind, string? Code, string? Label, string? Role, bool RequiredForCompletion);
