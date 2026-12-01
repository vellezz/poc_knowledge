using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Dictionaries;

public sealed record TermInput([property: ContractRequired] string? Name, [property: ContractRequired] string? Definition);
