using Materials.Domain.Codes;

namespace Materials.Application.Search;

public sealed record SearchQuery(string Text, LanguageCode Language, ExperienceCode Experience, string? Type, DictionaryCode? Tag,
    string? Level, string? AgeBand, int Limit, int Offset, bool SuggestOnly);
