namespace Materials.Infrastructure.Features.Reading;

internal sealed record PublishedContentRow(
    SummaryProjection Summary, string BodyMarkdown, int? CompletionPercent, int? CompletionMinSec, long? OfflineSizeBytes);
