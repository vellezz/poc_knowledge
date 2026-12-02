using System.Text.Json;

namespace Materials.Application.Features.Reading;

public sealed record ReadingContentDetail(ContentSummary Summary, int BodySchemaVersion, JsonElement Body,
    IReadOnlyList<ReadingPersonDto> Persons, IReadOnlyList<SourceDto> Sources, IReadOnlyList<ReadingFollowUpDto> FollowUps,
    IReadOnlyList<ReadingTermDto> Terms, CompletionDto Completion, IReadOnlyList<string> MediaCodes);
