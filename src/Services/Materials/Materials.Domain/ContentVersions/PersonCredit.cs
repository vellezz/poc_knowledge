using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.ContentVersions;

public sealed record PersonCredit(DictionaryCode Code, PersonRole Role);
