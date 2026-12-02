using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Persons;

public sealed record PersonInput([property: ContractRequired] string? Name, string? Title, string? Bio, string? PhotoMediaCode);
