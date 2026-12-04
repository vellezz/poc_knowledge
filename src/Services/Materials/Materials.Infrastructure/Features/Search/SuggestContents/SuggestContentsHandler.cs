using Materials.Application.Features;
using Materials.Application.Features.Search;
using Materials.Application.Features.Search.SuggestContents;
using Materials.Infrastructure.Search;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Features.Reading;
using MediatR;

namespace Materials.Infrastructure.Features.Search.SuggestContents;

internal sealed class SuggestContentsHandler(ISearchIndex index, ReaderDictionary dictionary, ContentSummaryReader contents, CourseSummaryReader courses)
    : IRequestHandler<SuggestContentsQuery, Result<IReadOnlyList<Suggestion>>>
{
    public const int SuggestLimit = 5;

    public async Task<Result<IReadOnlyList<Suggestion>>> Handle(SuggestContentsQuery query, CancellationToken cancellationToken)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        if (!SearchText.Create(query.Q).TryGetValue(out var text, out var invalidText)) return invalidText;
        var result = await index.SearchAsync(new SearchCriteria(text, reader.Language, reader.Experience,
            null, null, null, null, null, SuggestLimit, 0, SuggestOnly: true), cancellationToken);
        var foundContents = await contents.ByIdsAsync([.. result.Hits.Where(h => h.Kind == SubjectKind.Content).Select(h => h.Id)], reader, cancellationToken);
        var foundCourses = await courses.ByIdsAsync([.. result.Hits.Where(h => h.Kind == SubjectKind.Course).Select(h => h.Id)], reader, cancellationToken);
        return result.Hits
            .Where(h => foundContents.ContainsKey(h.Id) || foundCourses.ContainsKey(h.Id))
            .Select(h => foundCourses.TryGetValue(h.Id, out var course)
                ? new Suggestion(EnumText.ToText(h.Kind), course.Slug, course.Title)
                : new Suggestion(EnumText.ToText(h.Kind), foundContents[h.Id].Slug, foundContents[h.Id].Title))
            .ToList();
    }
}
