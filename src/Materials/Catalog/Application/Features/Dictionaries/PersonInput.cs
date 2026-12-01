using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Dictionaries;

public sealed record PersonInput([property: ContractRequired] string? Name, string? Title, string? Bio, string? PhotoMediaCode);
