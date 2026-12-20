namespace Materials.Api.Requests;

/// <summary>Ciało przejścia obiegu wersji materiału albo kursu.</summary>
/// <param name="Action">Krok obiegu: <c>submit</c>, <c>approve</c>, <c>reject</c>, <c>recall</c>, <c>send_back</c>, <c>publish</c>, <c>withdraw</c>, <c>comment</c> (uwaga w rozmowie o wersji, stan się nie zmienia), <c>schedule</c> (sprawdzona wersja opublikuje się sama w <c>publishAt</c>) albo <c>unschedule</c> (odwołanie tego terminu).</param>
/// <param name="Comment">Komentarz do dziennika obiegu (do 2000 znaków). Wymagany przy <c>reject</c> i <c>comment</c>; przy <c>reject</c> jest wtedy także uwagą recenzji dla autora.</param>
/// <param name="PublishAt">Termin publikacji dla <c>schedule</c>; musi być w przyszłości.</param>
public sealed record TransitionRequest(string? Action, string? Comment = null, DateTimeOffset? PublishAt = null);
