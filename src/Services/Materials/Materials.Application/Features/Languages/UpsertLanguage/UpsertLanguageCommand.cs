using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Languages.UpsertLanguage;

public sealed record UpsertLanguageCommand(string? Code, LanguageInput Input) : ICommand<Result<Upserted<LanguageDto>>>;
