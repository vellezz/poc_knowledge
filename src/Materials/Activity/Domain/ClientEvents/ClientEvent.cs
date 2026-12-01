using Materials.Activity.Domain.Checklists;
using Materials.Activity.Domain.Progress;
using Materials.Activity.Domain.Ratings;

namespace Materials.Activity.Domain.ClientEvents;

/// <summary>
/// Zdarzenie klienta po sprawdzeniu wartości: jeden podtyp na typ, z polami, których ten typ wymaga, w postaci obiektów
/// wartości. <see cref="OccurredAt"/> to czas klienta przycięty do czasu serwera (<see cref="Common.ClientTime"/>).
/// </summary>
public abstract record ClientEvent(Guid ClientEventId, DateTimeOffset OccurredAt)
{
    public abstract string Type { get; }

    /// <summary>
    /// Typ i wartości pól zdarzenia: zdarzenie gotowe do sprawdzeń wobec Katalogu albo powód pominięcia — nieznany typ
    /// (<c>unknown_type</c>), brak pola wymaganego przez typ albo wartość spoza zakresu (<c>invalid_value</c>). Pola,
    /// których typ nie używa, nie są sprawdzane.
    /// </summary>
    /// <param name="occurredAt">Czas zdarzenia po przycięciu (<see cref="Common.ClientTime.Clamp"/>).</param>
    public static ClientEventParse Parse(ClientEventInput input, DateTimeOffset occurredAt)
    {
        var id = input.ClientEventId;
        return input.Type switch
        {
            ClientEventTypes.ContentOpened => input is { ContentId: { } c, VersionId: { } v }
                ? Accept(new OpenContent(id, occurredAt, c, v))
                : Invalid(),
            ClientEventTypes.Progress => ParseProgress(input, occurredAt),
            ClientEventTypes.ChecklistItem => input is { Done: { } done, ContentId: { } c, VersionId: { } v }
                                              && ChecklistItem.TryCreate(input.BlockId, input.ItemId, out var item)
                ? Accept(new MarkChecklistItem(id, occurredAt, c, v, item, done))
                : Invalid(),
            ClientEventTypes.Rating => input is { ContentId: { } c, Rating: { } r } && Rating.TryCreate(r, out var rating)
                ? Accept(new RateContent(id, occurredAt, c, rating))
                : Invalid(),
            ClientEventTypes.FavoriteAdded => input is { ContentId: { } c } ? Accept(new AddFavorite(id, occurredAt, c)) : Invalid(),
            ClientEventTypes.FavoriteRemoved => input is { ContentId: { } c } ? Accept(new RemoveFavorite(id, occurredAt, c)) : Invalid(),
            ClientEventTypes.CourseEnrolled => input is { CourseId: { } c, CourseVersionId: { } v }
                ? Accept(new EnrollInCourse(id, occurredAt, c, v))
                : Invalid(),
            ClientEventTypes.LessonOpened => input is { CourseId: { } c, LessonId: { } l }
                ? Accept(new OpenLesson(id, occurredAt, c, l))
                : Invalid(),
            _ => ClientEventParse.Ignored(IgnoreReason.UnknownType),
        };
    }

    private static ClientEventParse ParseProgress(ClientEventInput input, DateTimeOffset occurredAt)
    {
        ProgressPercent? percent = null;
        Position? position = null;
        TimeSpentDelta? delta = null;
        if (input.ProgressPercent is { } p)
        {
            if (!ProgressPercent.TryCreate(p, out var value))
                return Invalid();
            percent = value;
        }

        if (input.Position is { } pos)
        {
            if (!Position.TryCreate(pos, out var value))
                return Invalid();
            position = value;
        }

        if (input.TimeSpentSecDelta is { } d)
        {
            if (!TimeSpentDelta.TryCreate(d, out var value))
                return Invalid();
            delta = value;
        }

        return input is { ContentId: { } c, VersionId: { } v }
            ? Accept(new ReportProgress(input.ClientEventId, occurredAt, c, v, percent, position, delta))
            : Invalid();
    }

    private static ClientEventParse Accept(ClientEvent e) => ClientEventParse.Accepted(e);

    private static ClientEventParse Invalid() => ClientEventParse.Ignored(IgnoreReason.InvalidValue);
}
