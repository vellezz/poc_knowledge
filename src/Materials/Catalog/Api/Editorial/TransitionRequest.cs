using Materials.Shared.Domain;

namespace Materials.Catalog.Api.Editorial;

/// <summary>Ciało przejścia obiegu wersji (materiału albo kursu).</summary>
/// <param name="To">Stan docelowy.</param>
/// <param name="Comment">Komentarz (wymagany przy niektórych przejściach).</param>
public sealed record TransitionRequest([property: ContractRequired] string? To, string? Comment);
