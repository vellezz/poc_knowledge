using Materials.Application.BuildingBlocks;

namespace Materials.Application.Features.Persons;

/// <summary>Osoba; <see cref="PhotoMediaCode"/> to base62 identyfikatora z rejestru mediów (D19).</summary>
[ContractName("DictionariesPersonDto")]
public sealed record PersonDto(string Code, string Language, string Name, string? Title, string? Bio, string? PhotoMediaCode);
