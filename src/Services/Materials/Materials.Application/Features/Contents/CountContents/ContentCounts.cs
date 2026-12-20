namespace Materials.Application.Features.Contents.CountContents;

/// <summary>How many contents each view of the list has; each number is what the list gives with the filter of the same meaning.</summary>
public sealed record ContentCounts(
    int InReview, int StaleTranslations, int ReviewOverdue, int All, int Todo, int Draft, int Approved, int Published, int Withdrawn)
{
    /// <summary>Ile materiałów jest w koszu.</summary>
    public int Deleted { get; init; }
}
