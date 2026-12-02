namespace Materials.Application.Features.ContentVersions.GetVersion;

/// <summary>Wiersz spisu odwołań; <see cref="Code"/> to base62 dla rodzajów zewnętrznych, kod własny dla <c>content|term</c>.</summary>
public sealed record ReferenceDto(string Kind, string Code, string Placement, string? Role, bool RequiredForCompletion);
