namespace Materials.Infrastructure.Features.Reading;

/// <summary>Opublikowana wersja widocznego materiału: streszczenie i kolumny szczegółów (treść, ukończenie, rozmiar offline).</summary>
internal sealed record PublishedContentRow(
    SummaryProjection Summary, int BodySchemaVersion, string BodyJson, int? CompletionPercent, int? CompletionMinSec, long? OfflineSizeBytes);
