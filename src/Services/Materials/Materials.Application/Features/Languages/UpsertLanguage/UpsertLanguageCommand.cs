using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Languages.UpsertLanguage;

public sealed record UpsertLanguageCommand(LanguageCode? Code, LanguageInput Input) : ICommand<Result<Upserted<LanguageDto>>>;
