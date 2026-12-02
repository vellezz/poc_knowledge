using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Tags.DeleteTag;

public sealed record DeleteTagCommand(DictionaryCode? Code, LanguageCode? Language) : ICommand;
