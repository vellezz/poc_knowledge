using Materials.Domain.Library.Common;
using Materials.Application.Features.Library.MyLibrary;
using Materials.Application.Features.Reading;
using Materials.Application.Paging;
using Materials.Infrastructure.Features.Reading;

namespace Materials.Infrastructure.Features.Library.MyLibrary;

internal sealed class MyContentListing(ActivityReader activity, ContentSummaryReader contents)
{
    public const int MaxUnderlyingPages = 10;

    public async Task<Page<MyContentItem>> PageAsync(
        ReaderContext reader, UserId userId, PageRequest<ActivityKey> request,
        Func<ActivityKey?, int, Task<IReadOnlyList<ActivityEntry>>> read, CancellationToken ct)
    {
        var limit = request.Limit;
        var fetch = limit + 1;
        var visible = new List<ContentSummary>();
        var position = request.After;
        var more = true;
        for (var page = 0; page < MaxUnderlyingPages && more; page++)
        {
            var rows = await read(position, fetch);
            var summaries = await contents.ByIdsAsync([.. rows.Select(r => r.ContentId)], reader, ct);
            var full = false;
            foreach (var row in rows)
            {
                var shown = summaries.TryGetValue(row.ContentId, out var summary);
                if (shown && visible.Count == limit)
                {
                    full = true; // jest kolejna widoczna pozycja: strona pełna, ten wiersz zostaje dla następnej
                    break;
                }

                position = row.Key; // zużyty — także niewidoczny wiersz za ostatnią pozycją strony
                if (shown)
                    visible.Add(summary!);
            }

            more = full || rows.Count == fetch;
            if (full)
                break;
        }

        var states = await activity.StatesAsync(userId, [.. visible.Select(s => s.Id)], reader.Language, ct);
        var items = visible.Select(s => new MyContentItem(s, states[s.Id])).ToList();
        var next = more && position is { } last ? Cursor.Encode(last) : null;
        return new Page<MyContentItem>(items, next);
    }
}
