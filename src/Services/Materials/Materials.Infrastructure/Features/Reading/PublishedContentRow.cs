namespace Materials.Infrastructure.Features.Reading;

internal sealed record PublishedContentRow(
    SummaryProjection Summary, int BodySchemaVersion, string BodyJson, int? CompletionPercent, int? CompletionMinSec, long? OfflineSizeBytes);
