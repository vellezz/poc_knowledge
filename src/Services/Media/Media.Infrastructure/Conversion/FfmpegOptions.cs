using System.ComponentModel.DataAnnotations;

namespace Media.Infrastructure.Conversion;

public sealed class FfmpegOptions
{
    public const string Section = "Ffmpeg";

    [Required]
    public string Path { get; set; } = "ffmpeg";

    /// <summary>The still picture that makes a video of the audio.</summary>
    [RegularExpression(@"^\d{2,4}x\d{2,4}$")]
    public string VideoSize { get; set; } = "640x360";

    [Range(1, 60)]
    public int FrameRate { get; set; } = 1;

    [RegularExpression(@"^\d{2,3}k$")]
    public string AudioBitrate { get; set; } = "192k";
}
