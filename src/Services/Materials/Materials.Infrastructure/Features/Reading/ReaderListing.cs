using Materials.Application.Features.Reading;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Languages;
using Materials.Domain.Workflow;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

internal static class ReaderListing
{
    public static IQueryable<TVersion> Ordered<TVersion, TId>(IQueryable<TVersion> versions, ReaderPage page, string collation)
        where TVersion : EditorialVersion<TId>
        where TId : struct, IEquatable<TId>, IComparable<TId>, IStronglyTypedId<TId>
    {
        var after = page.Paging.After;
        if (page.Sort == ReaderSort.Newest)
        {
            if (after is not null)
            {
                var at = after.PublishedAt;
                var id = TId.From(after.VersionId);
                versions = versions.Where(v => v.PublishedAt < at || (v.PublishedAt == at && v.Id.CompareTo(id) > 0));
            }

            return versions.OrderByDescending(v => v.PublishedAt).ThenBy(v => v.Id);
        }

        // EF writes the collation name into the SQL text as it is, so it has to be a plain identifier.
        if (!Collation.IsWellFormed(collation))
            throw new InvalidOperationException($"Kolacja '{collation}' ze słownika języków ma niedozwolone znaki.");

        if (after is not null)
        {
            var title = after.Title;
            var id = TId.From(after.VersionId);
            versions = versions.Where(v => string.Compare(EF.Functions.Collate(v.Title, collation), title) > 0
                || (EF.Functions.Collate(v.Title, collation) == title && v.Id.CompareTo(id) > 0));
        }

        return versions.OrderBy(v => EF.Functions.Collate(v.Title, collation)).ThenBy(v => v.Id);
    }
}
