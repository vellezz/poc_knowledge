using Media.Application.Paging;
using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

public sealed record ListMediaQuery(MediaSearch Search, string? View = null, string? Sort = null, string? Cursor = null, int? Limit = null)
    : IRequest<Result<Page<MediaListItem>>>;

public sealed record MediaListItem(string Code, string Kind, string ContentType, long SizeBytes, string OriginalFileName, DateTimeOffset CreatedAt, string Status,
    string? Alt, IReadOnlyList<string> AltLanguages, IReadOnlyList<string> Labels, DateOnly? RightsExpireOn, int? DurationSeconds,
    DateTimeOffset? DeletedAt, string? DeletedBy);

internal sealed class ListMediaHandler(IMediaFileRepository files, TimeProvider clock) : IRequestHandler<ListMediaQuery, Result<Page<MediaListItem>>>
{
    public async Task<Result<Page<MediaListItem>>> Handle(ListMediaQuery query, CancellationToken cancellationToken)
    {
        if (!query.Search.ToFilter(clock.GetUtcNow()).TryGetValue(out var filter, out var invalidFilter)) return invalidFilter;
        if (ParseView(query.View) is not { } view) return Invalid("view", "Widok to all, undescribed, unused, preparing, expired albo bin.");
        if (ParseSort(query.Sort) is not { } sort) return Invalid("sort", "Kolejność to newest, oldest, name albo largest.");
        if (!PageRequest<MediaPageKey>.Create(query.Limit, query.Cursor).TryGetValue(out var page, out var invalidPage)) return invalidPage;
        if (page.After is { } after && after.Sort != sort) return PagingErrors.InvalidCursor;

        var rows = await files.ListAsync(filter, view, sort, page.After, page.Limit + 1, cancellationToken);
        var items = rows.Take(page.Limit)
            .Select(f => new MediaListItem(
                f.Code.Value, MediaKindNames.Of(f.Kind), f.ContentType.Value, f.SizeBytes, f.OriginalFileName, f.CreatedAt, MediaStatusNames.Of(f),
                f.Texts.FirstOrDefault(t => t.Language == filter.Language)?.Alt,
                [.. f.Texts.Where(t => !string.IsNullOrEmpty(t.Alt)).Select(t => t.Language.Value).Order(StringComparer.Ordinal)],
                MediaLabelNames.Of(f), f.RightsExpireOn, f.DurationSeconds, f.DeletedAt, f.DeletedBy))
            .ToList();
        return new Page<MediaListItem>(items, page.NextCursor(rows, f => MediaPageKey.Of(f, sort)));
    }

    private static MediaView? ParseView(string? text) => text switch
    {
        null or "all" => MediaView.All,
        "undescribed" => MediaView.Undescribed,
        "unused" => MediaView.Unused,
        "preparing" => MediaView.Preparing,
        "expired" => MediaView.Expired,
        "bin" => MediaView.Bin,
        _ => null,
    };

    private static MediaSort? ParseSort(string? text) => text switch
    {
        null or "newest" => MediaSort.Newest,
        "oldest" => MediaSort.Oldest,
        "name" => MediaSort.Name,
        "largest" => MediaSort.Largest,
        _ => null,
    };

    private static Failure Invalid(string field, string message) => Failure.Validation(ValidationError.ForField(field, MediaErrorCodes.InvalidValue, message));
}
