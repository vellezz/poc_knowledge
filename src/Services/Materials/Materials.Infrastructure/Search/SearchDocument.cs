using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Infrastructure.Search;

public sealed record SearchDocument(Guid ContentId, LanguageCode Language, string Slug, string Type, string Title,
    string? Summary, IReadOnlyList<string> TagNames, IReadOnlyList<string> TagCodes, string BodyText,
    IReadOnlyList<ExperienceCode> Experiences, string? Level, string? AgeBand, long PublishedAtUnix);
