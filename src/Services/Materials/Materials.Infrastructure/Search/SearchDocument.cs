using Materials.Application.Features;
using Materials.Application.Features.Search;
using Materials.Domain.Codes;

namespace Materials.Infrastructure.Search;

// Type is the content type; a course has none.
public sealed record SearchDocument(Guid Id, SubjectKind Kind, LanguageCode Language, string Slug, string? Type, string Title,
    string? Summary, IReadOnlyList<string> TagNames, IReadOnlyList<string> TagCodes, string BodyText,
    IReadOnlyList<ExperienceCode> Experiences, string? Level, string? AgeBand, long PublishedAtUnix);
