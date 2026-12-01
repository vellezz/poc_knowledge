using Materials.Shared.Domain;

namespace Materials.Shared.Persistence;

/// <summary>Indeks unikalny, który w bazie pilnuje reguły <see cref="Rule"/>.</summary>
public sealed record UniqueRuleIndex(UniqueRule Rule, string IndexName);
