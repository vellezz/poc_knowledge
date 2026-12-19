namespace Media.Domain;

public enum VimeoState
{
    /// <summary>Audio that waits for its conversion.</summary>
    Pending,

    /// <summary>A video the editor is sending to Vimeo.</summary>
    Uploading,

    Processing,

    Ready,

    Failed,
}
