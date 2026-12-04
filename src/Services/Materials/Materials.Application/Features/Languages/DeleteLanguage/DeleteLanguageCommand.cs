using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.Languages.DeleteLanguage;

public sealed record DeleteLanguageCommand(string? Code) : ICommand;
