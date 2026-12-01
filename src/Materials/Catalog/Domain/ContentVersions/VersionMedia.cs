using Materials.Catalog.Domain.Contents;
namespace Materials.Catalog.Domain.ContentVersions;

/// <summary>Medium z rejestru mediów użyte w treści wersji (spis liczony przy każdym zapisie).</summary>
public sealed class VersionMedia
{
    private VersionMedia()
    {
    }

    internal VersionMedia(Guid mediaId) => MediaId = mediaId;

    public Guid MediaId { get; private set; }
}
