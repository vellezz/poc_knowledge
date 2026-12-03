using Materials.Application.Editorial;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;

namespace Materials.Application.Features.ContentVersions;

public sealed record WrittenVersion(Guid Id, int VersionNo, string State, DateTimeOffset? PublishedAt, string RowVersion, string BodyMarkdown)
{
    public static WrittenVersion From(ContentVersion version)
        => new(version.Id.Value, version.VersionNo.Value, EnumText.ToText(version.State), version.PublishedAt,
            RowVersionText.Format(version.RowVersion), version.Body.Markdown);
}
