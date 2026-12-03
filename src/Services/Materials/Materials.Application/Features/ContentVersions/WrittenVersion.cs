using Materials.Domain.Common;
using Materials.Domain.ContentVersions;

namespace Materials.Application.Features.ContentVersions;

public sealed record WrittenVersion(Guid Id, int VersionNo, string State, DateTimeOffset? PublishedAt, string RowVersion, string BodyMarkdown)
{
    public static WrittenVersion From(ContentVersion version)
        => new(version.Id.Value, version.VersionNo.Value, EnumText.ToText(version.State), version.PublishedAt,
            Convert.ToBase64String(version.RowVersion), version.Body.Markdown);
}
