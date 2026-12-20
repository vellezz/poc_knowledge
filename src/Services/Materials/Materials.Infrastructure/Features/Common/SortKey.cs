using Materials.Application.Common;

namespace Materials.Infrastructure.Features.Common;

/// <summary>The place of the last row of a page in the order it was read in; a cursor of another order is refused.</summary>
internal sealed record SortKey(ListSort Sort, DateTimeOffset UpdatedAt, string Title, DateOnly Review, Guid Id);

internal static class SortCollation
{
    /// <summary>Titles go in the order of the Polish alphabet, whatever the size of the letters.</summary>
    public const string Name = "Polish_100_CI_AS";
}
