using Materials.Domain.Common;

namespace Materials.Domain.Common;

/// <summary>Fakty o wersji potrzebne do wyliczenia nieaktualności tłumaczenia.</summary>
public sealed record VersionLineFact(Guid Id, string Language, int VersionNo, VersionState State, bool IsMajorChange);
