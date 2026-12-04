using Materials.Domain.Codes;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Progress;

public sealed class ReadingPosition
{
    private ReadingPosition()
    {
    }

    internal ReadingPosition(UserId userId, Guid contentId, LanguageCode language, int position, DateTimeOffset at)
    {
        UserId = userId;
        ContentId = contentId;
        Language = language;
        Position = position;
        UpdatedAt = at;
    }

    public UserId UserId { get; private set; }

    public Guid ContentId { get; private set; }

    public LanguageCode Language { get; private set; }

    public int Position { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    internal void MoveForwardTo(int position, DateTimeOffset at)
    {
        if (position <= Position) return;
        Position = position;
        UpdatedAt = at;
    }
}
