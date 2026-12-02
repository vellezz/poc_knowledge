using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Tags.UpsertTag;

/// <summary>Utworzenie albo zmiana nazwy tagu w języku (<c>PUT /v1/editorial/tags/{code}/{language}</c>).</summary>
[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record UpsertTag(DictionaryCode? Code, LanguageCode? Language, TagInput Input) : ICommand<Result<Upserted<TagDto>>>, IRerunnableCommand;
