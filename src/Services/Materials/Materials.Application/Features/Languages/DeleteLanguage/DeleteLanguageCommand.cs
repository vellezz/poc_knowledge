using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Languages.DeleteLanguage;

public sealed record DeleteLanguageCommand(LanguageCode? Code) : ICommand;
