using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Infrastructure.Search;

public sealed record SearchCriteria(string Text, LanguageCode Language, ExperienceCode Experience, ContentType? Type, DictionaryCode? Tag,
    string? Level, string? AgeBand, int Limit, int Offset, bool SuggestOnly);
