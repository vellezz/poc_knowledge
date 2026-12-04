namespace Materials.Infrastructure.Features.Library;

internal sealed record ActivityEntry(Guid ContentId, DateTimeOffset At)
{
    public ActivityKey Key => new(At, ContentId);
}
