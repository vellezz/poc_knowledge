using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.Library.Quizzes.RecordQuizCompletion;

/// <summary>
/// Zaliczenie quizu przez użytkownika (zdarzenie <c>QuizCompleted</c> serwisu testów, D17/D19). Przypadek użycia
/// wywoływany przez system: wysyła go wyłącznie konsument magistrali (<c>QuizCompletedConsumer</c>), użytkownik pochodzi
/// z wiadomości, nie z tokenu — żadne API HTTP go nie udostępnia (test architektury). Dostarczanie jest „co najmniej raz”,
/// więc obsługa jest idempotentna. Wymagane: niepusty <paramref name="EventId"/> i <paramref name="CompletedAt"/> różny od
/// wartości domyślnej (brak pola w wiadomości) — inaczej <c>invalid_message</c>; najwcześniejszy czas zaliczenia zostaje na
/// zawsze, więc czas "0001-01-01" z brakującego pola nie może go nadpisać. Zakres <c>materials.activity</c> ma tożsamość
/// systemowa Workera (wszystkie zakresy).
/// </summary>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record RecordQuizCompletion(string UserId, Guid QuizId, DateTimeOffset CompletedAt, Guid EventId) : ICommand, IRerunnableCommand;
