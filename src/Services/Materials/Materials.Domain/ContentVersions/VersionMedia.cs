using Materials.Domain.Contents;
namespace Materials.Domain.ContentVersions;

public sealed class VersionMedia
{
    private VersionMedia()
    {
    }

    internal VersionMedia(Guid mediaId) => MediaId = mediaId;

    public Guid MediaId { get; private set; }
}
