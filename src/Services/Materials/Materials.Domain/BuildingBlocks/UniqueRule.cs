namespace Materials.Domain.BuildingBlocks;

/// <summary>
/// Reguła unikalności, której ostatecznym arbitrem jest indeks unikalny w bazie (np. slug materiału). Nazwa jest logiczna;
/// infrastruktura wie, który indeks ją pilnuje.
/// </summary>
public sealed record UniqueRule(string Name);
