using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Dictionaries;

public sealed record LanguageInput([property: ContractRequired] string? Name, [property: ContractRequired] string? Collation);
