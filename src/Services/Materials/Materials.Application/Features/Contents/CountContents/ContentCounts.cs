namespace Materials.Application.Features.Contents.CountContents;

/// <summary>Contents that wait for someone; each number is what the list gives with the filter of the same meaning.</summary>
public sealed record ContentCounts(int InReview, int StaleTranslations, int ReviewOverdue);
