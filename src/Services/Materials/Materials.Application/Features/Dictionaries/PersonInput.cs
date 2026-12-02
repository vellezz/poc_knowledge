using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Dictionaries;

public sealed record PersonInput([property: ContractRequired] string? Name, string? Title, string? Bio, string? PhotoMediaCode);
