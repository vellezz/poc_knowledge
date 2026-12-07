namespace Materials.Domain.CourseVersions;

public sealed class CourseMedia
{
    private CourseMedia()
    {
    }

    internal CourseMedia(Guid mediaId) => MediaId = mediaId;

    public Guid MediaId { get; private set; }
}
