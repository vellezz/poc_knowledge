using Materials.Application.BuildingBlocks;

namespace Materials.Application.Features.Reading;

/// <summary>Pozycja „co dalej”: <see cref="Kind"/> to <c>quiz|exercise|test|tool</c>, <see cref="Code"/> to base62.</summary>
[ContractName("ReadingFollowUpDto")]
public sealed record FollowUpDto(string Kind, string Code, string? Label, string Role);
