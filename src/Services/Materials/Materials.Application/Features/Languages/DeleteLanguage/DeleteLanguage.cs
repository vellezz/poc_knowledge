using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Languages.DeleteLanguage;

[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record DeleteLanguage(LanguageCode? Code) : ICommand;
