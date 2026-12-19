using Media.Application.Paging;
using Media.Application.Ports;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

public sealed record ListMediaQuery(string? Kind, string? Q, string? Cursor, int? Limit) : IRequest<Result<Page<MediaListItem>>>;

public sealed record MediaListItem(string Code, string Kind, string ContentType, long SizeBytes, string OriginalFileName, DateTimeOffset CreatedAt, string Status,
    IReadOnlyList<string> AltLanguages);

internal sealed class ListMediaHandler(IMediaFileRepository files) : IRequestHandler<ListMediaQuery, Result<Page<MediaListItem>>>
{
    public async Task<Result<Page<MediaListItem>>> Handle(ListMediaQuery query, CancellationToken cancellationToken)
    {
        if (!MediaKindNames.Parse(query.Kind).TryGetValue(out var kind, out var invalidKind)) return invalidKind;
        if (!PageRequest<MediaPageKey>.Create(query.Limit, query.Cursor).TryGetValue(out var page, out var invalidPage)) return invalidPage;

        var rows = await files.ListAsync(kind, query.Q, page.After, page.Limit + 1, cancellationToken);
        var items = rows.Take(page.Limit)
            .Select(f => new MediaListItem(
                f.Code.Value, MediaKindNames.Of(f.Kind), f.ContentType.Value, f.SizeBytes, f.OriginalFileName, f.CreatedAt, MediaStatusNames.Of(f),
                [.. f.Texts.Where(t => !string.IsNullOrEmpty(t.Alt)).Select(t => t.Language.Value).Order(StringComparer.Ordinal)]))
            .ToList();
        return new Page<MediaListItem>(items, page.NextCursor(rows, f => new MediaPageKey(f.CreatedAt, f.Id)));
    }
}
