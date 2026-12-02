using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

/// <summary>
/// Pozycja listy „co dalej”: <see cref="Kind"/> to <c>quiz|exercise|test|tool</c>, <see cref="Code"/> to base62,
/// <see cref="Role"/> to <c>checks|suggests</c> albo brak (domyślna wg rodzaju).
/// <see cref="RequiredForCompletion"/> wolno ustawić tylko dla quizu.
/// </summary>
public sealed record FollowUpItem([property: ContractRequired] string Kind, [property: ContractRequired] string Code, string? Label, string? Role, bool RequiredForCompletion);
