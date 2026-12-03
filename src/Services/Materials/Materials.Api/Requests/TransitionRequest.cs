using System.ComponentModel.DataAnnotations;

namespace Materials.Api.Requests;

/// <summary>Ciało przejścia obiegu wersji kursu.</summary>
/// <param name="To">Stan docelowy.</param>
/// <param name="Comment">Komentarz (wymagany przy niektórych przejściach).</param>
public sealed record TransitionRequest([property: Required] string? To, string? Comment = null);
