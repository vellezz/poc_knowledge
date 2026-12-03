using Materials.Application.Features.Library.MyLibrary;
using Materials.Application.Paging;
using Materials.Domain.Library.Common;
using Materials.Infrastructure.Features.Reading;

namespace Materials.Infrastructure.Features.Library.MyLibrary;

internal sealed class MyContentListing(ActivityReader activity, ContentSummaryReader contents)
{
    public async Task<Page<MyContentItem>> PageAsync(
        ReaderContext reader, UserId userId, PageRequest<ActivityKey> page, IReadOnlyList<ActivityEntry> rows, CancellationToken ct)
    {
        var shown = rows.Take(page.Limit).ToList();
        var summaries = await contents.ByIdsAsync([.. shown.Select(r => r.ContentId)], reader, ct);
        var states = await activity.StatesAsync(userId, [.. summaries.Keys], reader.Language, ct);
        // A material withdrawn between the two reads has no summary any more and is left out.
        var items = shown.Where(r => summaries.ContainsKey(r.ContentId))
            .Select(r => new MyContentItem(summaries[r.ContentId], states[r.ContentId]))
            .ToList();
        return new Page<MyContentItem>(items, page.NextCursor(rows, r => r.Key));
    }
}
