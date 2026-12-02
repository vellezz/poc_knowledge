using Materials.Domain.BuildingBlocks;

namespace Materials.Api.Controllers.Editorial;

/// <summary>Ciało tworzenia wersji materiału.</summary>
/// <param name="Language">Kod języka wersji.</param>
/// <param name="FromVersionId">Wersja, której treść kopiuje nowa wersja (opcjonalnie).</param>
public sealed record CreateVersionRequest([property: ContractRequired] string? Language, Guid? FromVersionId);
