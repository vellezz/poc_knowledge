using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Application.Search;

public sealed record SearchQuery(string Text, LanguageCode Language, ExperienceCode Experience, ContentType? Type, DictionaryCode? Tag,
    string? Level, string? AgeBand, int Limit, int Offset, bool SuggestOnly);
