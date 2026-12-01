using Materials.Activity.Domain.Common;

namespace Materials.Activity.Domain.Enrollments;

/// <summary>
/// Zapisy na kursy. Kolejność blokad w transakcji zdarzenia: najpierw wiersze wszystkich otwartych zapisów użytkownika
/// (<see cref="LockOpenAsync"/>, w porządku kursu), potem wiersze stanu materiału — dwa zdarzenia kończące różne lekcje
/// tego samego kursu idą po kolei, a drugie widzi zatwierdzone ukończenie pierwszego.
/// </summary>
public interface IEnrollmentRepository
{
    /// <summary>Czy użytkownik ma jakikolwiek otwarty zapis (odczyt bez blokady).</summary>
    Task<bool> HasOpenAsync(UserId userId, CancellationToken ct);

    /// <summary>
    /// Blokuje do końca transakcji wszystkie otwarte zapisy użytkownika (w porządku kursu) i je zwraca. Zapis wstawiony przez
    /// niezatwierdzoną transakcję jest czekany, a nie pomijany.
    /// </summary>
    Task<IReadOnlyList<Enrollment>> LockOpenAsync(UserId userId, CancellationToken ct);

    /// <summary>
    /// Przenosi istniejący zapis użytkownika na kurs na wersję <paramref name="enrollment"/> (<c>false</c>) albo dodaje nowy
    /// do zapisu jednostki pracy (<c>true</c>). Równoległe pierwsze zapisy: indeks unikalny i ponowienie zdarzenia.
    /// </summary>
    Task<bool> AddOrMoveAsync(Enrollment enrollment, CancellationToken ct);

    /// <summary>
    /// Ukończenie jednym warunkowym <c>UPDATE</c> zapisu (użytkownik, kurs, wersja) z <c>CompletedAt IS NULL</c>; <c>true</c>
    /// tylko dla tej transakcji, która je ustawiła. Wywołujący trzyma blokadę wiersza zapisu. Agregat przestaje być śledzony
    /// (zmiana jest już w bazie, zapis jednostki pracy nie może jej powtórzyć) i zostaje zgłoszony jednostce pracy, która zbierze
    /// jego zdarzenia.
    /// </summary>
    Task<bool> TryCompleteAsync(Enrollment enrollment, DateTimeOffset at, CancellationToken ct);

    /// <summary>Wersja kursu, na którą użytkownik jest zapisany, albo <c>null</c> (brak zapisu).</summary>
    Task<Guid?> EnrolledVersionAsync(UserId userId, Guid courseId, CancellationToken ct);

    /// <summary>Ostatnia otwarta lekcja zapisu (zastępuje poprzednią).</summary>
    Task SetLastLessonAsync(UserId userId, Guid courseId, Guid lessonId, CancellationToken ct);
}
