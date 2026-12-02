using System.Text.Json.Serialization;

namespace Materials.Application.Features.Library.MyLibrary;

public sealed record ContentStateDto(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Status,
    int ProgressPercent, int Position, long TimeSpentSec, DateTimeOffset? CompletedAt, bool IsFavorite, int? Rating,
    IReadOnlyList<ChecklistItemDone> ChecklistDone);
