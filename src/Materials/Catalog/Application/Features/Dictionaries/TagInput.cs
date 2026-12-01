using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Dictionaries;

public sealed record TagInput([property: ContractRequired] string? Name);
