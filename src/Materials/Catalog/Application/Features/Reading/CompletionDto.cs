namespace Materials.Catalog.Application.Features.Reading;

/// <summary>Warunek ukończenia: próg czytania, minimalny czas i wymagane quizy (base62).</summary>
public sealed record CompletionDto(int? Percent, int? MinSec, IReadOnlyList<string> RequiredQuizCodes);
