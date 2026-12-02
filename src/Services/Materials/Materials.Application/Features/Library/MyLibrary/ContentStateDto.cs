using System.Text.Json.Serialization;

namespace Materials.Application.Features.Library.MyLibrary;

/// <summary>
/// Stan materiału użytkownika dla języka żądania. <see cref="Status"/> to <c>started|completed</c> albo <c>null</c>
/// (materiał nigdy nie otwarty — zawsze w odpowiedzi, także jako <c>null</c>); <see cref="Position"/> to pozycja
/// w języku żądania (D9), 0 gdy jej nie ma; <see cref="ChecklistDone"/> — tylko odhaczone pozycje.
/// </summary>
public sealed record ContentStateDto(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Status,
    int ProgressPercent, int Position, long TimeSpentSec, DateTimeOffset? CompletedAt, bool IsFavorite, int? Rating,
    IReadOnlyList<ChecklistItemDone> ChecklistDone);
