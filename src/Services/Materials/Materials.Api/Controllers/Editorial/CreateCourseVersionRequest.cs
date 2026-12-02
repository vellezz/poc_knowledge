using Materials.Domain.BuildingBlocks;

namespace Materials.Api.Controllers.Editorial;

/// <summary>Ciało tworzenia wersji kursu.</summary>
/// <param name="Language">Kod języka wersji.</param>
/// <param name="FromVersionId">Wersja, którą kopiuje nowa wersja (opcjonalnie).</param>
public sealed record CreateCourseVersionRequest([property: ContractRequired] string? Language, Guid? FromVersionId);
