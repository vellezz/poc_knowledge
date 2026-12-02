namespace Materials.Application.Features.Versions;

public sealed record FollowUpDto(string Kind, string Code, string? Label, string Role, bool RequiredForCompletion, int Order);
