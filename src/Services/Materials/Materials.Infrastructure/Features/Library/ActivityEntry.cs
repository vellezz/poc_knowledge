namespace Materials.Infrastructure.Features.Library;

/// <summary>Wiersz listy biblioteki: materiał i jego czas sortowania (dodanie do ulubionych albo ostatnia aktywność).</summary>
internal sealed record ActivityEntry(Guid ContentId, DateTimeOffset At)
{
    public ActivityKey Key => new(At, ContentId);
}
