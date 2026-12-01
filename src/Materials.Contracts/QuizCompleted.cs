namespace Materials.Contracts;

/// <summary>
/// Zaliczenie quizu przez użytkownika, publikowane przez serwis testów (D17, identyfikatory GUID wg D19). Materiały je
/// konsumują (ukończenie materiałów wymagających quizu); samo nadejście oznacza zaliczenie, próg należy do serwisu testów.
/// Dostarczanie „co najmniej raz”: ta sama wiadomość może przyjść wielokrotnie.
/// </summary>
/// <param name="EventId">Identyfikator zdarzenia nadany przez nadawcę (wymagany).</param>
/// <param name="CompletedAt">Chwila zaliczenia (wymagana).</param>
/// <param name="UserId">Identyfikator użytkownika, <c>sub</c> jego tokenu, do 64 znaków (wymagany).</param>
/// <param name="QuizId">Identyfikator quizu (wymagany).</param>
/// <param name="AttemptId">Identyfikator podejścia (opcjonalny, materiały go nie używają).</param>
/// <param name="Score">Wynik (opcjonalny, materiały go nie używają).</param>
/// <param name="Language">Język quizu (opcjonalny, materiały go nie używają).</param>
public sealed record QuizCompleted(
    Guid EventId,
    DateTimeOffset CompletedAt,
    string UserId,
    Guid QuizId,
    Guid? AttemptId = null,
    decimal? Score = null,
    string? Language = null);
