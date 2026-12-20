using Media.Domain;

namespace Media.Application.Ports;

/// <param name="Words">Each is in the name or in the texts of the file.</param>
/// <param name="Language">The language an image has to be described in.</param>
/// <param name="Among">Only these files, or null for every one.</param>
/// <param name="Used">The files something uses; the registry does not know it by itself.</param>
/// <param name="Label">Only the files with this label.</param>
/// <param name="Today">The day the rights of a file are checked against.</param>
public sealed record MediaFilter(
    MediaKind? Kind, IReadOnlyList<string> Words, long? SizeBytes, LanguageCode Language, IReadOnlyList<Guid>? Among, IReadOnlyList<Guid> Used,
    MediaLabel? Label, DateOnly Today);

public enum MediaView
{
    All,

    /// <summary>Images without an alternative text.</summary>
    Undescribed,

    Unused,

    /// <summary>Files a reader cannot get yet, or at all when their processing has failed.</summary>
    Preparing,

    /// <summary>Files whose rights have ended.</summary>
    Expired,

    /// <summary>The bin: deleted files that can still be restored.</summary>
    Bin,
}

public enum MediaSort
{
    Newest,

    Oldest,

    Name,

    Largest,
}

public sealed record MediaCounts(int All, int Undescribed, int Unused, int Preparing, int Expired, int Bin);

/// <summary>A label and the number of files that carry it.</summary>
public sealed record MediaLabelCount(string Name, int Files);
