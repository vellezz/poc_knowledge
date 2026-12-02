using Materials.Domain.Codes;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Progress;

/// <summary>
/// Najdalsza pozycja czytania materiału w jednym języku (D9: długość tekstu różni się między językami), część
/// <see cref="ContentProgress"/>. Pozycja tylko rośnie.
/// </summary>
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

    /// <summary>Czas serwera przyjęcia zdarzenia, które ostatnio przesunęło pozycję.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Zgłoszona pozycja zastępuje zapisaną tylko wtedy, gdy jest dalej.</summary>
    internal void MoveForwardTo(int position, DateTimeOffset at)
    {
        if (position <= Position) return;
        Position = position;
        UpdatedAt = at;
    }
}
