using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Common;

/// <summary>Fakty o wersji potrzebne do wyliczenia nieaktualności tłumaczenia.</summary>
public sealed record VersionLineFact(Guid Id, LanguageCode Language, int VersionNo, VersionState State, bool IsMajorChange);
