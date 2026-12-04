using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Workflow;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Common;

internal sealed record VersionFacts(Guid Id, LanguageCode Language, int VersionNo, VersionState State, bool IsMajorChange);

internal static class StaleCheck
{
    public static bool IsStale(Guid? sourceVersionId, IReadOnlyCollection<VersionFacts> versionsOfContent)
        => TranslationStaleness.IsStale(sourceVersionId,
            [.. versionsOfContent.Select(v => new VersionLineFact(v.Id, v.Language, v.VersionNo, v.State, v.IsMajorChange))]);

    public static async Task<bool> IsStaleAsync<TVersion, TId>(IQueryable<TVersion> versionsOfSubject, Guid? sourceVersionId, CancellationToken ct)
        where TVersion : EditorialVersion<TId>
        where TId : struct, IEquatable<TId>, IStronglyTypedId<TId>
        => sourceVersionId is not null && IsStale(sourceVersionId, await versionsOfSubject.AsNoTracking()
            .Select(v => new VersionFacts(v.Id.Value, v.Language, v.VersionNo.Value, v.State, v.IsMajorChange))
            .ToListAsync(ct));
}
