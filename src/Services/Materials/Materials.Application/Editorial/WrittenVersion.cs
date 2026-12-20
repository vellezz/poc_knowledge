using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Workflow;

namespace Materials.Application.Editorial;

public sealed record WrittenVersion(Guid Id, int VersionNo, string State, DateTimeOffset? PublishedAt, string RowVersion, DateTimeOffset? PublishAt = null)
{
    public static WrittenVersion From<TId>(EditorialVersion<TId> version)
        where TId : struct, IEquatable<TId>, IStronglyTypedId<TId>
        => new(version.Id.Value, version.VersionNo.Value, EnumText.ToText(version.State), version.PublishedAt, RowVersionText.Format(version.RowVersion), version.PublishAt);
}
