using Materials.Application.BuildingBlocks;

namespace Materials.Application.Features.Reading;

/// <summary>Pojęcie użyte w treści, z definicją w języku żądania.</summary>
[ContractName("ReadingTermDto")]
public sealed record TermDto(string Code, string Name, string Definition);
