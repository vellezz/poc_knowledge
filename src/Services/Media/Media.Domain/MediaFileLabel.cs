namespace Media.Domain;

/// <summary>A label on a file.</summary>
public sealed class MediaFileLabel
{
    private MediaFileLabel()
    {
    }

    internal MediaFileLabel(MediaLabel name) => Name = name;

    public MediaLabel Name { get; private set; }
}
