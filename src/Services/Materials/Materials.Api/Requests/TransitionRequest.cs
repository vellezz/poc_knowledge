using System.ComponentModel.DataAnnotations;

namespace Materials.Api.Requests;

/// <summary>Ciało przejścia obiegu wersji materiału albo kursu.</summary>
/// <param name="Action">Krok obiegu: <c>submit</c>, <c>approve</c>, <c>reject</c>, <c>send_back</c>, <c>publish</c> albo <c>withdraw</c>.</param>
/// <param name="Comment">Komentarz do dziennika obiegu (do 2000 znaków). Wymagany przy <c>reject</c>; jest wtedy także uwagą recenzji dla autora.</param>
public sealed record TransitionRequest([property: Required] string? Action, string? Comment = null);
