using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Quizzes.Events;

/// <summary>Użytkownik pierwszy raz zaliczył quiz. Zdarzenie wewnętrzne: po nim sprawdza się ukończenie materiałów, które go wymagają.</summary>
/// <param name="OccurredAt">Czas zaliczenia (przycięty do czasu serwera).</param>
public sealed record QuizPassed(UserId UserId, Guid QuizId, DateTimeOffset OccurredAt) : IDomainEvent;
