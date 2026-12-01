using System.Text.Json;

namespace Materials.Catalog.Application.Features.Reading;

/// <summary>Szczegóły materiału: bloki (<c>BodyJson</c>, nigdy markdown) i wszystko, co ekran składa wokół nich.</summary>
public sealed record ContentDetail(ContentSummary Summary, int BodySchemaVersion, JsonElement Body,
    IReadOnlyList<PersonDto> Persons, IReadOnlyList<SourceDto> Sources, IReadOnlyList<FollowUpDto> FollowUps,
    IReadOnlyList<TermDto> Terms, CompletionDto Completion, IReadOnlyList<string> MediaCodes);
