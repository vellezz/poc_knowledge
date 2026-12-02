using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Common;

public sealed record VersionLineFact(Guid Id, LanguageCode Language, int VersionNo, VersionState State, bool IsMajorChange);
