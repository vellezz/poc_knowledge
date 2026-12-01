using Materials.Activity.Domain.Progress;

namespace Materials.Activity.Application.Reading;

/// <summary>
/// Odczyty Aktywności dla list „moje”: strony identyfikatorów w porządku keyset (widoczność składa <c>ContextMap</c>
/// z Katalogiem) i stany wielu materiałów naraz — po jednym zapytaniu na tabelę, bez zapytań na pozycję.
/// </summary>
public interface IActivityReader
{
    /// <summary>Ulubione od najnowszego dodania; po <paramref name="after"/> (wyłącznie).</summary>
    Task<IReadOnlyList<ActivityEntry>> FavoritesAsync(string userId, ActivityKey? after, int take, CancellationToken ct);

    /// <summary>Materiały z aktywnością od najnowszej; <paramref name="status"/> zawęża do rozpoczętych albo ukończonych.</summary>
    Task<IReadOnlyList<ActivityEntry>> HistoryAsync(string userId, UserContentStatus? status, ActivityKey? after, int take, CancellationToken ct);

    /// <summary>Stany podanych materiałów dla języka żądania (każdy identyfikator w wyniku, także bez żadnego wiersza).</summary>
    Task<IReadOnlyDictionary<Guid, ContentStateDto>> StatesAsync(string userId, IReadOnlyCollection<Guid> contentIds, string language, CancellationToken ct);

    /// <summary>Zapisy użytkownika od najnowszego.</summary>
    Task<IReadOnlyList<EnrollmentEntry>> EnrollmentsAsync(string userId, Guid? courseId, CancellationToken ct);

    /// <summary>Które z podanych materiałów użytkownik ukończył.</summary>
    Task<IReadOnlySet<Guid>> CompletedAsync(string userId, IReadOnlyCollection<Guid> contentIds, CancellationToken ct);
}
