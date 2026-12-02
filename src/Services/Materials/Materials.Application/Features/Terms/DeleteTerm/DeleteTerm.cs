using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Terms.DeleteTerm;

[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record DeleteTerm(DictionaryCode? Code, LanguageCode? Language) : ICommand;
