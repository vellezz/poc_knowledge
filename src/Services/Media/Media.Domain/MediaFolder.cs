using System.Globalization;
using Media.Domain.BuildingBlocks;

namespace Media.Domain;

/// <summary>
/// The folder a file is stored in: the one of the material or the course it was uploaded for, otherwise a shared one per month.
/// It says where the file was uploaded, not where it is used.
/// </summary>
public readonly record struct MediaFolder
{
    private MediaFolder(string value) => Value = value;

    public string Value { get; }

    public static Result<MediaFolder> Create(Guid? contentId, Guid? courseId, DateTimeOffset now)
    {
        if (contentId is not null && courseId is not null) return MediaErrors.AmbiguousFolder();
        if (contentId is { } content) return new MediaFolder($"materials/{content}");
        if (courseId is { } course) return new MediaFolder($"courses/{course}");
        return new MediaFolder(now.UtcDateTime.ToString("'shared/'yyyy'/'MM", CultureInfo.InvariantCulture));
    }

    public override string ToString() => Value;
}
