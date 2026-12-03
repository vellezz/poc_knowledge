using System.ComponentModel.DataAnnotations;

namespace Materials.Api.Requests;

/// <summary>Ciało przejścia obiegu wersji materiału albo kursu.</summary>
/// <param name="To">Stan docelowy: <c>in_review</c>, <c>approved</c>, <c>draft</c>, <c>published</c> albo <c>withdrawn</c>.</param>
/// <param name="Comment">Komentarz do dziennika obiegu (do 2000 znaków). Wymagany przy odrzuceniu wersji w recenzji
/// (<c>draft</c> ze stanu <c>in_review</c>); jest wtedy także uwagą recenzji dla autora.</param>
public sealed record TransitionRequest([property: Required] string? To, string? Comment = null);
