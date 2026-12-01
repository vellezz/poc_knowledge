using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Dictionaries;

public sealed record ExperienceInput([property: ContractRequired] string? Name);
