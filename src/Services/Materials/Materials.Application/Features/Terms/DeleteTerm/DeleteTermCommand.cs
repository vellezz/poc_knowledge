using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Terms.DeleteTerm;

public sealed record DeleteTermCommand(DictionaryCode? Code, LanguageCode? Language) : ICommand;
