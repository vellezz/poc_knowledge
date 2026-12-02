using Materials.Domain.BuildingBlocks;

namespace Materials.Api.Controllers.Editorial;

/// <summary>Ciało przejścia obiegu wersji kursu.</summary>
/// <param name="To">Stan docelowy.</param>
/// <param name="Comment">Komentarz (wymagany przy niektórych przejściach).</param>
public sealed record TransitionRequest([property: ContractRequired] string? To, string? Comment);
