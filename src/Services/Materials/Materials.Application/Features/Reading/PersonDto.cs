using Materials.Application.BuildingBlocks;

namespace Materials.Application.Features.Reading;

/// <summary>Osoba z podpisu w języku żądania; <see cref="Role"/> to <c>author|reviewer</c>.</summary>
[ContractName("ReadingPersonDto")]
public sealed record PersonDto(string Code, string Name, string? Title, string? Bio, string? PhotoMediaCode, string Role);
