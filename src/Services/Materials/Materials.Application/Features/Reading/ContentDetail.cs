using System.Text.Json;
using Materials.Application.BuildingBlocks;

namespace Materials.Application.Features.Reading;

/// <summary>Szczegóły materiału: bloki (<c>BodyJson</c>, nigdy markdown) i wszystko, co ekran składa wokół nich.</summary>
[ContractName("ReadingContentDetail")]
public sealed record ContentDetail(ContentSummary Summary, int BodySchemaVersion, JsonElement Body,
    IReadOnlyList<PersonDto> Persons, IReadOnlyList<SourceDto> Sources, IReadOnlyList<FollowUpDto> FollowUps,
    IReadOnlyList<TermDto> Terms, CompletionDto Completion, IReadOnlyList<string> MediaCodes);
