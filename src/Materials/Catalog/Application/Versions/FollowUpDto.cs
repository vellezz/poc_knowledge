namespace Materials.Catalog.Application.Versions;

public sealed record FollowUpDto(string Kind, string Code, string? Label, string Role, bool RequiredForCompletion, int Order);
