using System.Text.Json;
using Materials.Application.BuildingBlocks;

namespace Materials.Application.Features.Reading;

[ContractName("ReadingContentDetail")]
public sealed record ContentDetail(ContentSummary Summary, int BodySchemaVersion, JsonElement Body,
    IReadOnlyList<PersonDto> Persons, IReadOnlyList<SourceDto> Sources, IReadOnlyList<FollowUpDto> FollowUps,
    IReadOnlyList<TermDto> Terms, CompletionDto Completion, IReadOnlyList<string> MediaCodes);
