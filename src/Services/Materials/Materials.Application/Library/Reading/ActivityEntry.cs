namespace Materials.Application.Library.Reading;

/// <summary>Wiersz listy z Aktywności: materiał i jego czas sortowania (dodanie do ulubionych albo ostatnia aktywność).</summary>
public sealed record ActivityEntry(Guid ContentId, DateTimeOffset At)
{
    public ActivityKey Key => new(At, ContentId);
}
